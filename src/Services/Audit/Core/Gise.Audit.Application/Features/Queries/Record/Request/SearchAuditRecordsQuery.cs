using Gise.Audit.Application.Common;
using Gise.Audit.Application.Features.Queries.Record.Response;
using MediatR;

namespace Gise.Audit.Application.Features.Queries.Record.Request;

public sealed class SearchAuditRecordsQuery : IRequest<PagedResult<SearchAuditRecordsResponse>>
{
    public string? Action { get; set; }

    public string? Outcome { get; set; }

    public string? ActorId { get; set; }

    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
