using Gise.Order.Application.Sagas;
using Gise.Order.Domain.Enums;
using Gise.Order.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.Order.SagaWorker;

// Cevabı gelmeyen sipariş sessizce bekler: ilerlemeyenler Slack'e bildirilir (tasarım 3.13).
internal sealed class StuckOrdersHealthCheck : IHealthCheck
{
    // MassTransit durumu adıyla saklar: nameof adın kaymasını önler.
    private const string SeatsPending = nameof(OrderStateMachine.SeatsPending);
    private const string PaymentPending = nameof(OrderStateMachine.PaymentPending);
    private const string PaymentProcessing = nameof(OrderStateMachine.PaymentProcessing);
    private const string SeatsConfirming = nameof(OrderStateMachine.SeatsConfirming);
    private const string TicketsIssuing = nameof(OrderStateMachine.TicketsIssuing);

    private static readonly string[] ExpiryBound = [PaymentPending, PaymentProcessing];

    // Sıra önem sırasıdır: para alınmış siparişler başta.
    private enum Problem { TicketsIssuing, SeatsConfirming, ExpiryMissed, SeatsPending, NotStarted }

    private readonly OrderDbContext _db;
    private readonly int _maxStepMinutes;
    private readonly int _expiryGraceMinutes;

    public StuckOrdersHealthCheck(OrderDbContext db, IConfiguration configuration)
    {
        _db = db;
        var settings = configuration.GetRequiredSection("StuckOrders");
        _maxStepMinutes = settings.GetValue<int>("MaxStepMinutes");
        _expiryGraceMinutes = settings.GetValue<int>("ExpiryGraceMinutes");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var now = DateTime.UtcNow;
            var stepCutoff = now.AddMinutes(-_maxStepMinutes);
            var expiryCutoff = now.AddMinutes(-_expiryGraceMinutes);

            var sagas = _db.Set<OrderState>().AsNoTracking();
            var orders = _db.Orders.AsNoTracking();

            // Siparişin son güncellendiği an, son ilerlediği andır.
            var stuck = await (
                    from saga in sagas
                    join order in orders on saga.CorrelationId equals order.Id
                    where (ExpiryBound.Contains(saga.CurrentState) && order.ExpiresAt < expiryCutoff)
                       || (!ExpiryBound.Contains(saga.CurrentState) && (order.UpdatedAt ?? order.CreatedAt) < stepCutoff)
                    select new { order.Id, saga.CurrentState, order.ExpiresAt, Progress = order.UpdatedAt ?? order.CreatedAt })
                .ToListAsync(cancellationToken);

            var notStarted = await orders
                .Where(order => order.Status == OrderStatus.Pending
                    && order.CreatedAt < stepCutoff
                    && !sagas.Any(saga => saga.CorrelationId == order.Id))
                .Select(order => new { order.Id, order.CreatedAt })
                .ToListAsync(cancellationToken);

            var found = new List<(Guid Id, Problem Problem, DateTime Since)>();
            foreach (var row in stuck)
            {
                found.Add(row.CurrentState switch
                {
                    TicketsIssuing => (row.Id, Problem.TicketsIssuing, row.Progress),
                    SeatsConfirming => (row.Id, Problem.SeatsConfirming, row.Progress),
                    SeatsPending => (row.Id, Problem.SeatsPending, row.Progress),
                    _ => (row.Id, Problem.ExpiryMissed, row.ExpiresAt)
                });
            }
            foreach (var row in notStarted)
                found.Add((row.Id, Problem.NotStarted, row.CreatedAt));

            if (found.Count == 0)
                return HealthCheckResult.Healthy($"Takılan sipariş yok (açık sipariş: {await sagas.CountAsync(cancellationToken)}).");

            // Slack 300 karakterde keser: önem sırasıyla, her kategori nereye bakılacağını söyler.
            var parts = found.GroupBy(item => item.Problem).OrderBy(group => group.Key)
                .Select(group => $"{Label(group.Key)} ({LookAt(group.Key)}): {group.Count()}, en eskisi {Age(now - group.Min(item => item.Since))}");
            var description = $"{found.Count} sipariş takıldı: {string.Join("; ", parts)}.";
            var data = new Dictionary<string, object>
            {
                ["toplam"] = found.Count,
                ["siparisler"] = string.Join(", ", found.OrderBy(item => item.Since).Take(10).Select(item => item.Id))
            };

            return HealthCheckResult.Unhealthy(description, data: data);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("Takılan siparişler denetlenemedi: veritabanı sorgusu yapılamadı.", ex);
        }
    }

    private static string Label(Problem problem) => problem switch
    {
        Problem.TicketsIssuing => "para alındı, bilet çıkmadı",
        Problem.SeatsConfirming => "para alındı, koltuk satılmadı",
        Problem.ExpiryMissed => "süresi doldu ama kapanmadı",
        Problem.SeatsPending => "koltuk tutma cevap vermedi",
        _ => "sipariş akışı başlamadı"
    };

    private static string LookAt(Problem problem) => problem switch
    {
        Problem.TicketsIssuing => "ticket-command-worker",
        Problem.SeatsConfirming or Problem.SeatsPending => "reservation-command-worker",
        Problem.ExpiryMissed => "order-saga-worker",
        _ => "order-saga-worker, RabbitMQ"
    };

    private static string Age(TimeSpan age)
        => age.TotalMinutes < 120 ? $"{(int)age.TotalMinutes} dk" : $"{(int)age.TotalHours} sa";
}
