using Gise.Reservation.Application.Features.Queries.EventSeat.Response;

namespace Gise.Reservation.Application.Interfaces;

// Koltuk haritasının kısa süreli, süreç içi önbelleği (bkz. tasarım 3.7). Yoğun anda aynı etkinliğin haritasını çok kişi
// birden ister; her biri için bütün koltuklar PostgreSQL'den okunup Redis'e koltuk sayısı kadar anahtarlık bir MGET atılırsa
// servis yanıt veremez hâle gelir. Burada aynı etkinliğin haritası aynı anda en fazla bir kez kurulur ve bekleyenler onu paylaşır.
public interface ISeatMapCache
{
    // load: haritayı kuran iş; yalnızca gerekirse çağrılır. İsteği başlatanın ömründen ve iptalinden bağımsız çalışır
    // (sonucu başkaları da bekliyor olabilir), bu yüzden kendi DI scope'unu açmalıdır.
    //
    // fresh false ise, TTL içinde kurulmuş harita kabul edilir. true ise yalnızca bu istek geldikten sonra kurulmaya
    // başlanmış harita kabul edilir: o anda süren bir kuruluma katılmaz, ondan sonra başlayacak olana katılır.
    // Başarısız kurulum (ör. 404) saklanmaz; hata onu bekleyenlere iletilir.
    Task<GetEventSeatsResponse> GetAsync(Guid eventId, bool fresh, Func<CancellationToken, Task<GetEventSeatsResponse>> load,
        CancellationToken cancellationToken);
}
