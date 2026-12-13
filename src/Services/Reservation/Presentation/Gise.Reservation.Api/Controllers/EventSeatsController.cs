using Gise.Reservation.Application.Features.Queries.EventSeat.Request;
using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Reservation.Api.Controllers;

// /api/events Catalog'un; Reservation'ın uçları gateway'de /api/reservation altında.
[ApiController]
[Route("api/reservation/events")]
public sealed class EventSeatsController : ControllerBase
{
    private readonly IMediator _mediator;

    public EventSeatsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // Koltuk haritası herkese açık. Harita kısa süreli önbellekten gelebilir (bkz. tasarım 3.7); istemci "Cache-Control: no-cache"
    // gönderirse bu istekten sonra kurulmuş harita verilir (HTTP'nin "yeniden doğrula" isteği).
    [HttpGet("{eventId:guid}/seats")]
    public async Task<ActionResult<GetEventSeatsResponse>> GetSeats(Guid eventId, CancellationToken cancellationToken)
    {
        var fresh = Request.GetTypedHeaders().CacheControl?.NoCache == true;
        return Ok(await _mediator.Send(new GetEventSeatsQuery { EventId = eventId, Fresh = fresh }, cancellationToken));
    }
}
