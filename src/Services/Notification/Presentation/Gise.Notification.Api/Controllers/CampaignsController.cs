using Gise.Authentication;
using Gise.Exceptions;
using Gise.Notification.Api.Authentication;
using Gise.Notification.Application.Features.Commands.Campaign.Request;
using Gise.Notification.Application.Features.Commands.Campaign.Response;
using Gise.Notification.Application.Features.Queries.Campaign.Request;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Notification.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/campaigns")]
public sealed class CampaignsController : ControllerBase
{
    private readonly IMediator _mediator;

    public CampaignsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<GetCampaignsResponse>> GetAll([FromQuery] GetCampaignsQuery query, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(query, cancellationToken));

    // Giden e-posta geri alınamaz: son 5 dakikada girilmiş 2FA kodu istenir.
    [HttpPost]
    [RequireRecentTwoFactor]
    public async Task<ActionResult<CreateCampaignResponse>> Create([FromBody] CreateCampaignCommand command, CancellationToken cancellationToken)
    {
        command.CreatedBy = User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub");
        command.Title = command.Title?.Trim() ?? string.Empty;
        command.Description = command.Description?.Trim() ?? string.Empty;

        return Accepted(await _mediator.Send(command, cancellationToken));
    }
}
