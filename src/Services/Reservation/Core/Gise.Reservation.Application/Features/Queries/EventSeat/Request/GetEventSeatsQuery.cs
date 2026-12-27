using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using MediatR;

namespace Gise.Reservation.Application.Features.Queries.EventSeat.Request;

public sealed class GetEventSeatsQuery : IRequest<GetEventSeatsResponse>
{
    public Guid EventId { get; set; }

    // Ön yüz canlı kanala abone olduktan sonra: bu istekten sonra okunmuş harita şart.
    public bool Fresh { get; set; }
}
