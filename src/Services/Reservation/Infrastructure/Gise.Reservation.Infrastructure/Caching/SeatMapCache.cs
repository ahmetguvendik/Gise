using System.Collections.Concurrent;
using System.Globalization;
using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using Gise.Reservation.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Gise.Reservation.Infrastructure.Caching;

// Süreç belleğinde, etkinlik başına aynı anda tek kurulum; taze istek eski kurulumu kabul etmez (tasarım 3.7).
public sealed class SeatMapCache : ISeatMapCache
{
    private const double DefaultTtlSeconds = 1;

    private readonly TimeProvider _time;
    private readonly TimeSpan _ttl;

    private readonly long _ttlTimestamp;
    private readonly ConcurrentDictionary<Guid, Slot> _slots = new();

    public SeatMapCache(TimeProvider time, IConfiguration configuration)
    {
        _time = time;
        var seconds = double.TryParse(configuration["Cache:SeatMapTtlSeconds"], NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : DefaultTtlSeconds;
        _ttl = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
        _ttlTimestamp = (long)(_ttl.TotalSeconds * time.TimestampFrequency);
    }

    public async Task<GetEventSeatsResponse> GetAsync(Guid eventId, bool fresh,
        Func<CancellationToken, Task<GetEventSeatsResponse>> load, CancellationToken cancellationToken)
    {
        var arrived = _time.GetTimestamp();
        var acceptFrom = fresh ? arrived : arrived - _ttlTimestamp;

        while (true)
        {
            Task<GetEventSeatsResponse>? usable = null;
            Task? running = null;

            var slot = _slots.GetOrAdd(eventId, static _ => new Slot());
            lock (slot)
            {
                // Bu arada boşaltıldı; yeni slot alınır.
                if (slot.Removed)
                    continue;

                var current = slot.Current;
                if (current is null || current.Task.IsFaulted || current.Task.IsCanceled)
                    usable = Start(eventId, slot, load);
                else if (current.StartedAt >= acceptFrom)
                    usable = current.Task;
                else if (!current.Task.IsCompleted)
                    running = current.Task;
                else
                    usable = Start(eventId, slot, load);
            }

            if (usable is not null)
                return await usable.WaitAsync(cancellationToken);

            // Süren iş istekten eski: bitince sonrakine katılınır; o hata verirse kendi kurulumunu yapar.
            try
            {
                await running!.WaitAsync(cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
            }
        }
    }

    // slot kilidi altında çağrılır.
    private Task<GetEventSeatsResponse> Start(Guid eventId, Slot slot, Func<CancellationToken, Task<GetEventSeatsResponse>> load)
    {
        var startedAt = _time.GetTimestamp();
        // Sonucu başkaları da bekliyor: isteğin iptalinden bağımsız; Task.Run ile kilit dışında başlar.
        var flight = new Flight(startedAt, Task.Run(() => load(CancellationToken.None)));
        slot.Current = flight;
        _ = ForgetAsync(eventId, slot, flight);
        return flight.Task;
    }

    // Hatalı kurulum hemen, başarılı olan TTL dolunca bırakılır.
    private async Task ForgetAsync(Guid eventId, Slot slot, Flight flight)
    {
        try
        {
            await flight.Task.ConfigureAwait(false);
            if (_ttl > TimeSpan.Zero)
                await Task.Delay(_ttl, _time).ConfigureAwait(false);
        }
        catch
        {
            // Yalnızca gözlenmemiş hata kalmasın diye yutulur.
        }

        lock (slot)
        {
            if (!ReferenceEquals(slot.Current, flight))
                return;

            slot.Current = null;
            slot.Removed = true;
            _slots.TryRemove(new KeyValuePair<Guid, Slot>(eventId, slot));
        }
    }

    private sealed class Slot
    {
        public Flight? Current;
        public bool Removed;
    }

    private sealed class Flight(long startedAt, Task<GetEventSeatsResponse> task)
    {
        public long StartedAt { get; } = startedAt;
        public Task<GetEventSeatsResponse> Task { get; } = task;
    }
}
