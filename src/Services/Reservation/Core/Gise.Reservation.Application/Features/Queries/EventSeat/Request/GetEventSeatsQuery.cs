using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using MediatR;

namespace Gise.Reservation.Application.Features.Queries.EventSeat.Request;

// Koltuk haritası: bölümler, fiyatları ve hangi koltuğun boş olduğu. Herkese açık.
public sealed class GetEventSeatsQuery : IRequest<GetEventSeatsResponse>
{
    public Guid EventId { get; set; }

    // Kısa süreli önbellekteki (ISeatMapCache) sonuç yetmez: bu istek geldikten sonra okunmuş bir harita istenir. Ön yüz,
    // canlı kanala (SeatMap) abone olduktan sonra haritayı bununla yeniler: abonelikten önceki değişiklikler kanaldan
    // gelmez, haritada olmak zorundadır (bkz. tasarım 3.11).
    public bool Fresh { get; set; }
}
