using Gise.Catalog.Application.Caching;
using Gise.Catalog.Application.Features.Queries.Event.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Queries.Event.Request;

public sealed class GetEventByIdQuery : IRequest<GetEventByIdResponse>, ICacheableQuery
{
    public Guid Id { get; set; }

    public string? UserId { get; set; }
    public bool IsAdmin { get; set; }

    public string CacheKey => CacheKeys.Event(Id);

    public string CacheGroup => CacheGroups.Event;
}
