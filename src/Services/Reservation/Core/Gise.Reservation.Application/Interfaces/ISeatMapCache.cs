using Gise.Reservation.Application.Features.Queries.EventSeat.Response;

namespace Gise.Reservation.Application.Interfaces;

// Aynı etkinliğin haritası aynı anda en fazla bir kez kurulur, bekleyenler paylaşır (tasarım 3.7).
public interface ISeatMapCache
{
    // load kendi DI scope'unu açmalıdır; fresh ise yalnızca bu istekten sonra başlayan kurulum kabul edilir.
    Task<GetEventSeatsResponse> GetAsync(Guid eventId, bool fresh, Func<CancellationToken, Task<GetEventSeatsResponse>> load,
        CancellationToken cancellationToken);
}
