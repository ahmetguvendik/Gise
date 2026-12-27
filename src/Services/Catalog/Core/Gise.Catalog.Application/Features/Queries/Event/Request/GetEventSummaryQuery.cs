using Gise.Catalog.Application.Caching;
using Gise.Catalog.Application.Features.Queries.Event.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Queries.Event.Request;

public sealed class GetEventSummaryQuery : IRequest<GetEventSummaryResponse>, ICacheableQuery
{
    public Guid EventId { get; set; }

    public string CacheKey => CacheKeys.EventSummary(EventId);

    public string CacheGroup => CacheGroups.EventSummary;
}
