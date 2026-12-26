using Gise.Exceptions;
using Gise.Reservation.Application.Features.Commands.SalesQueue.Request;
using Gise.Reservation.Application.Features.Queries.SalesQueue.Request;
using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Reservation.Api.Controllers;

// Satış saati olan etkinliğin bekleme sırası (bkz. tasarım 5.2). Sıradaki yer hesaba verilir, bu yüzden giriş gerekir.
// Sıraya bir kez POST ile girilir (denetim kaydına yazılır); sonraki yoklamalar GET ile.
[ApiController]
[Authorize]
[Route("api/reservation/events/{eventId:guid}/queue")]
public sealed class SalesQueueController : ControllerBase
{
    private readonly IMediator _mediator;

    public SalesQueueController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<SalesQueueStatusResponse>> Get(Guid eventId, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetSalesQueueStatusQuery { EventId = eventId, CustomerId = CustomerId() }, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<SalesQueueStatusResponse>> Join(Guid eventId, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new JoinSalesQueueCommand { EventId = eventId, CustomerId = CustomerId() }, cancellationToken));

    private string CustomerId() => User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub");
}
