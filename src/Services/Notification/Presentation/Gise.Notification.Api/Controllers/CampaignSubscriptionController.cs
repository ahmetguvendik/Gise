using Gise.Exceptions;
using Gise.Notification.Application.Features.Commands.Campaign.Request;
using Gise.Notification.Application.Features.Queries.Campaign.Request;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Notification.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/campaigns")]
public sealed class CampaignSubscriptionController : ControllerBase
{
    private readonly IMediator _mediator;

    public CampaignSubscriptionController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("subscription")]
    public async Task<ActionResult<GetCampaignSubscriptionResponse>> Get(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetCampaignSubscriptionQuery
        {
            CustomerId = CustomerId,
            Email = User.FindFirst("email")?.Value ?? string.Empty,
            EmailVerified = EmailVerified
        }, cancellationToken));

    [HttpPut("subscription")]
    public async Task<IActionResult> Set([FromBody] SetCampaignSubscriptionCommand command, CancellationToken cancellationToken)
    {
        command.CustomerId = CustomerId;
        command.Email = User.FindFirst("email")?.Value ?? throw UnauthorizedException.MissingClaim("email");
        command.EmailVerified = EmailVerified;

        await _mediator.Send(command, cancellationToken);
        return NoContent();
    }

    // E-postadaki bağlantıdan giriş yapmadan çıkılır; kodu yalnızca e-postayı alan bilir.
    [HttpPost("unsubscribe")]
    [AllowAnonymous]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeCampaignCommand command, CancellationToken cancellationToken)
    {
        await _mediator.Send(command, cancellationToken);
        return NoContent();
    }

    private string CustomerId => User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub");

    private bool EmailVerified => string.Equals(User.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase);
}
