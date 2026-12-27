using Gise.Audit.Application.Common;
using Gise.Audit.Application.Features.Queries.Record.Request;
using Gise.Audit.Application.Features.Queries.Record.Response;

namespace Gise.Audit.Application.Interfaces;

public interface IAuditRecordReader
{
    Task<PagedResult<SearchAuditRecordsResponse>> SearchAsync(SearchAuditRecordsQuery query, CancellationToken cancellationToken);
}
