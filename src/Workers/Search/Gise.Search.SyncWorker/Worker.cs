using System.Runtime.CompilerServices;
using Gise.Contracts.Grpc.Catalog;
using Gise.Contracts.Grpc.Reservation;
using Gise.HealthChecks;
using Gise.Logging;
using Gise.Search.Application.Interfaces;
using Gise.Search.Domain.Documents;

namespace Gise.Search.SyncWorker;

public sealed class Worker : BackgroundService
{
    // Catalog en fazla 500 kabul ediyor.
    private const int PageSize = 200;

    private readonly IEventIndex _eventIndex;
    private readonly CatalogGrpc.CatalogGrpcClient _catalog;
    private readonly ReservationGrpc.ReservationGrpcClient _reservation;
    private readonly WorkerHeartbeat _heartbeat;
    private readonly ILogger<Worker> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _retryDelay;
    private readonly TimeSpan _grpcTimeout;

    public Worker(
        IEventIndex eventIndex,
        CatalogGrpc.CatalogGrpcClient catalog,
        ReservationGrpc.ReservationGrpcClient reservation,
        WorkerHeartbeat heartbeat,
        ILogger<Worker> logger,
        IConfiguration configuration)
    {
        _eventIndex = eventIndex;
        _catalog = catalog;
        _reservation = reservation;
        _heartbeat = heartbeat;
        _logger = logger;

        var sync = configuration.GetRequiredSection("Sync");
        _interval = TimeSpan.FromSeconds(sync.GetValue<int>("IntervalSeconds"));
        _retryDelay = TimeSpan.FromSeconds(sync.GetValue<int>("RetryDelaySeconds"));
        _grpcTimeout = TimeSpan.FromSeconds(configuration.GetRequiredSection("Catalog").GetValue<int>("GrpcTimeoutSeconds"));
    }

    // İlk tur hemen: dizin yoksa arama açılışta boş kalmasın.
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = _interval;
            try
            {
                using var activity = AppTracing.StartLinked("search.sync", traceParent: null);
                var count = await _eventIndex.ReplaceAllAsync(FetchPublishedEventsAsync(stoppingToken), stoppingToken);
                _logger.LogDebug("Arama dizini yenilendi: {Count} etkinlik.", count);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Arama eski dizinle devam eder.
                _logger.LogError(ex, "Arama dizini yenilenemedi.");
                delay = _retryDelay;
            }

            // try/catch dışında: hata alan döngü canlıdır; yalnızca asılı kalan nabız atamaz.
            _heartbeat.Beat();

            await Task.Delay(delay, stoppingToken);
        }
    }

    // Tur sırasında yayınlanıp atlanan etkinlik bir sonraki turda gelir.
    private async IAsyncEnumerable<EventDocument> FetchPublishedEventsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var page = 0; ; page++)
        {
            var reply = await _catalog.ListPublishedEventsAsync(
                new ListPublishedEventsRequest { Page = page, PageSize = PageSize },
                deadline: DateTime.UtcNow.Add(_grpcTimeout),
                cancellationToken: cancellationToken);

            // Reservation yoksa tur başarısız olur: arama son bilinen koltuk durumuyla sürer.
            var availability = new Dictionary<string, EventAvailability>();
            if (reply.Events.Count > 0)
            {
                var request = new GetAvailabilityRequest();
                request.EventIds.AddRange(reply.Events.Select(e => e.EventId));
                var seats = await _reservation.GetAvailabilityAsync(
                    request, deadline: DateTime.UtcNow.Add(_grpcTimeout), cancellationToken: cancellationToken);
                availability = seats.Events.ToDictionary(a => a.EventId);
            }

            foreach (var item in reply.Events)
                yield return ToDocument(item, availability.GetValueOrDefault(item.EventId));

            if (!reply.HasMore)
                yield break;
        }
    }

    private static EventDocument ToDocument(PublishedEventItem item, EventAvailability? availability) => new()
    {
        Id = Guid.Parse(item.EventId),
        VenueId = Guid.Parse(item.VenueId),
        Title = item.Title,
        StartsAt = item.StartsAt.ToDateTime(),
        VenueName = item.VenueName,
        City = item.City,
        MinPrice = item.MinPriceKurus / 100m,
        PosterKey = string.IsNullOrEmpty(item.PosterKey) ? null : item.PosterKey,
        SeatCount = availability?.SeatCount,
        AvailableCount = availability?.AvailableCount
    };
}
