using System.Collections.Concurrent;
using System.Globalization;
using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using Gise.Reservation.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Gise.Reservation.Infrastructure.Caching;

// Koltuk haritası için kısa süreli, süreç içi önbellek (bkz. tasarım 3.7). Redis'te değil bellekte: harita yarım MB'a varır
// ve her kopya kendi sonucunu tutarsa yeter; bir kopyanın bayatlaması da ötekini etkilemez.
//
// Tek kural var: her istek, belli bir andan önce kurulmaya başlamış haritayı kabul etmez. Normal istek için o an "şimdi eksi
// TTL" (Cache:SeatMapTtlSeconds, varsayılan 1 sn; 0 önbelleği kapatır), taze istek için "şimdi". Haritayı kuran iş en fazla
// bir tane çalışır: kabul edilebilir bir iş (süren ya da TTL içinde bitmiş) varsa istek ona katılır, yoksa ve süren bir iş
// de yoksa yenisini başlatır, süren iş yetmiyorsa (taze istek) onun bitmesini bekleyip sonrakine katılır. Bu yüzden:
//  - yoğun anda aynı etkinlik için kurulum sayısı istek sayısına değil, kurulumun süresine bağlıdır;
//  - taze istek hiçbir zaman eski veri görmez; en kötü ihtimalle iki kurulum süresi kadar bekler.
public sealed class SeatMapCache : ISeatMapCache
{
    private const double DefaultTtlSeconds = 1;

    private readonly TimeProvider _time;
    private readonly TimeSpan _ttl;

    // TTL, TimeProvider.GetTimestamp biriminde.
    private readonly long _ttlTimestamp;
    private readonly ConcurrentDictionary<Guid, Slot> _slots = new();

    public SeatMapCache(TimeProvider time, IConfiguration configuration)
    {
        _time = time;
        // Geçersiz bir değer (sayı değil) okumayı bozmaz: varsayılana düşülür.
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
                // Bu arada boşaltılıp sözlükten çıkarıldı; yenisiyle devam.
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

            // Süren iş bu istekten önce başladı. Bitince ya yenisi başlar ya da başkasının başlattığına katılınır. İş hata
            // verdiyse bu istek kendi kurulumunu yapar; kendi iptali ise olduğu gibi iletilir.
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
        // Kurulum onu başlatan isteğin iptalinden bağımsız: sonucu başka istekler de bekliyor. Task.Run: kilit altında
        // kurulumun ilk adımları çalışmasın.
        var flight = new Flight(startedAt, Task.Run(() => load(CancellationToken.None)));
        slot.Current = flight;
        _ = ForgetAsync(eventId, slot, flight);
        return flight.Task;
    }

    // Başarısız kurulum hemen, başarılı olan TTL dolunca bırakılır; yerine başkası geçtiyse dokunulmaz.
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
            // Hata onu bekleyenlere zaten iletildi; burada yalnızca gözlenmemiş hata kalmasın diye yutulur.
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

    // Etkinlik başına en son başlatılan kurulum (süren ya da bitmiş). Alanlar kendi kilidi altında okunur ve yazılır.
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
