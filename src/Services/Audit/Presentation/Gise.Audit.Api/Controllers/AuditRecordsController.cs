using Gise.Audit.Api.Authentication;
using Gise.Audit.Application.Common;
using Gise.Audit.Application.Features.Queries.Record.Request;
using Gise.Audit.Application.Features.Queries.Record.Response;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gise.Audit.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/audit/records")]
public sealed class AuditRecordsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuditRecordsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<SearchAuditRecordsResponse>>> Search([FromQuery] SearchAuditRecordsQuery query, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(query, cancellationToken));
}
