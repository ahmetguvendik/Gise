using Gise.Exceptions;
using Gise.Identity.Application.Features.Queries.Account.Request;
using Gise.Identity.Application.Features.Queries.Account.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Identity.Api.Controllers;

// Ad ve oturumları tarayıcı Keycloak'tan kendisi okur; burada yalnızca okuyamadıkları.
[ApiController]
[Authorize]
[Route("api/account")]
public sealed class AccountController : ControllerBase
{
    private readonly IMediator _mediator;

    public AccountController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("activity")]
    public async Task<ActionResult<IReadOnlyList<GetMyActivityResponse>>> GetActivity(CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new GetMyActivityQuery
        {
            UserId = User.FindFirst("sub")?.Value ?? throw UnauthorizedException.MissingClaim("sub")
        }, cancellationToken));
}
