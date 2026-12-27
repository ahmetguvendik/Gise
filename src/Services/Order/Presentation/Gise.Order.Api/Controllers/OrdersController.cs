using Gise.Exceptions;
using Gise.Authentication;
using Gise.Order.Application.Features.Commands.Order.Request;
using Gise.Order.Application.Features.Commands.Order.Response;
using Gise.Order.Application.Features.Queries.Order.Request;
using Gise.Order.Application.Features.Queries.Order.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Order.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    // OrderConfiguration'daki CustomerName sütunuyla aynı.
    private const int MaxCustomerNameLength = 200;

    private readonly IMediator _mediator;

    public OrdersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    public async Task<ActionResult<CreateOrderResponse>> Create([FromBody] CreateOrderCommand command, CancellationToken cancellationToken)
    {
        command.CustomerId = User.FindFirst("sub")?.Value
            ?? throw UnauthorizedException.MissingClaim("sub");
        // Token'da e-posta yoksa sipariş yine açılır; bildirim gitmez.
        command.CustomerEmail = User.FindFirst("email")?.Value ?? string.Empty;
        // Keycloak adı 200 karakteri aşabilir: sütuna sığacak kadarı alınır.
        var name = User.FindFirst("name")?.Value ?? string.Empty;
        command.CustomerName = name.Length > MaxCustomerNameLength ? name[..MaxCustomerNameLength] : name;

        var result = await _mediator.Send(command, cancellationToken);
        return AcceptedAtAction(nameof(GetById), new { id = result.OrderId }, result);
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<GetMyOrdersResponse>>> GetMine(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetMyOrdersQuery
        {
            CustomerId = User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub")
        }, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GetOrderByIdResponse>> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetOrderByIdQuery
        {
            OrderId = id,
            CustomerId = User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub"),
            IsAdmin = User.IsInRole(Roles.Admin)
        }, cancellationToken));

    [HttpPost("{id:guid}/pay")]
    public async Task<ActionResult<PayOrderResponse>> Pay(Guid id, [FromBody] PayOrderCommand command, CancellationToken cancellationToken)
    {
        command.OrderId = id;
        command.CustomerId = User.FindFirst("sub")?.Value
            ?? throw UnauthorizedException.MissingClaim("sub");

        var result = await _mediator.Send(command, cancellationToken);
        return AcceptedAtAction(nameof(GetById), new { id }, result);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new CancelOrderCommand
        {
            OrderId = id,
            CustomerId = User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub"),
            IsAdmin = User.IsInRole(Roles.Admin),
            HasRecentTwoFactor = User.HasRecentTwoFactor()
        }, cancellationToken);

        return Accepted();
    }
}
