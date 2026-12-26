using Gise.Order.Application.Sagas;
using Gise.Order.Domain.Enums;
using Gise.Order.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.Order.SagaWorker;

// Takılan sipariş denetimi (bkz. tasarım 3.13 ve 4.3). Sipariş her adımda bir komutun cevabını bekler; komutu yapacak
// worker kapalıysa, takıldıysa ya da mesaj hata kuyruğuna düştüyse cevap hiç gelmez ve sipariş sessizce bekler. Bu kontrol
// açık siparişlere bakar, ilerlemeyenleri adıyla söyler; sağlık paneli /health'i yoklar, Slack'e haber verir.
//
// Her adımın bekleyebileceği süre farklı:
//  - Koltuk tutma, koltuk satışı, bilet çıkarma: makine işi, saniyeler sürer. Son ilerlemeden MaxStepMinutes geçtiyse takılı.
//  - Ödeme beklenirken ve ödeme sürerken: müşteriye ve sağlayıcıya bağlı, uzun sürebilir; ama saga'nın zaman aşımı süre
//    dolunca siparişi kapatır. Süre ExpiryGraceMinutes'ten uzun süre önce dolduysa zamanlayıcı çalışmamış demektir.
//    (Kart sonu 0005 gibi cevapsız ödeme süre dolana kadar beklemek zorunda; erken alarm vermez.)
//  - Sipariş açıldı ama saga'sı hiç başlamadı (sipariş Pending, saga satırı yok): MaxStepMinutes'ten eskiyse takılı.
// Kapanan saga'nın satırı silindiği için bitmiş siparişler bu kontrole hiç girmez.
//
// "ready" etiketi yok: yalnızca /health'te görünür. Takılan sipariş worker'ı hazır-değil yapmaz, orkestratör de yeniden
// başlatmaz (yeniden başlatmak takılan siparişi çözmez).
internal sealed class StuckOrdersHealthCheck : IHealthCheck
{
    // MassTransit durumları bu adlarla saklar (order_sagas.current_state); nameof, adın durum makinesinden kaymasını önler.
    private const string SeatsPending = nameof(OrderStateMachine.SeatsPending);
    private const string PaymentPending = nameof(OrderStateMachine.PaymentPending);
    private const string PaymentProcessing = nameof(OrderStateMachine.PaymentProcessing);
    private const string SeatsConfirming = nameof(OrderStateMachine.SeatsConfirming);
    private const string TicketsIssuing = nameof(OrderStateMachine.TicketsIssuing);

    // Süresi dolunca saga'nın zaman aşımıyla kapanan durumlar.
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

            // Order tablosunun en son güncellendiği an, siparişin son ilerlediği andır: açılış, koltukların tutulması,
            // "Öde" (bkz. OrderStateMachine'deki SetOrderStatusAsync ve MarkPaymentProcessingAsync). Hiç güncellenmediyse açılış.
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

            // Slack mesajına yalnızca bu cümle girer ve bildirici 300 karakterde keser: her kategori nereye bakılacağını
            // kendi içinde söyler, önem sırasıyla dizilir; kesilirse en önemsizi gider. Hangi siparişler olduğu data'da.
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

    // Takılan adımı yapması gereken worker.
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
