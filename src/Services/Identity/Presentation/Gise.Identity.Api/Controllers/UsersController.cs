using Gise.Authentication;
using Gise.Exceptions;
using Gise.Identity.Application.Common;
using Gise.Identity.Api.Authentication;
using Gise.Identity.Application.Features.Commands.User.Request;
using Gise.Identity.Application.Features.Queries.User.Request;
using Gise.Identity.Application.Features.Queries.User.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Identity.Api.Controllers;

// Değiştiren uçlar son 5 dakikada girilmiş 2FA kodu ister.
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<SearchUsersResponse>>> Search([FromQuery] SearchUsersQuery query, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(query, cancellationToken));

    [HttpPut("{id:guid}/roles/{role}")]
    [RequireRecentTwoFactor]
    public async Task<IActionResult> GrantRole(Guid id, string role, CancellationToken cancellationToken)
    {
        await _mediator.Send(new GrantRoleCommand { UserId = id.ToString(), Role = role, RequestedBy = CurrentUserId }, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/roles/{role}")]
    [RequireRecentTwoFactor]
    public async Task<IActionResult> RevokeRole(Guid id, string role, CancellationToken cancellationToken)
    {
        await _mediator.Send(new RevokeRoleCommand { UserId = id.ToString(), Role = role, RequestedBy = CurrentUserId }, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/disable")]
    [RequireRecentTwoFactor]
    public async Task<IActionResult> Disable(Guid id, [FromBody] DisableUserCommand command, CancellationToken cancellationToken)
    {
        command.UserId = id.ToString();
        command.RequestedBy = CurrentUserId;
        command.Reason = command.Reason?.Trim() ?? string.Empty;

        await _mediator.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/enable")]
    [RequireRecentTwoFactor]
    public async Task<IActionResult> Enable(Guid id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new EnableUserCommand { UserId = id.ToString(), RequestedBy = CurrentUserId }, cancellationToken);
        return NoContent();
    }

    private string CurrentUserId => User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub");
}
