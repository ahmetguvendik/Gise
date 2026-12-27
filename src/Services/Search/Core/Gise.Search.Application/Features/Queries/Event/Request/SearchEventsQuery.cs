using Gise.Search.Application.Features.Queries.Event.Response;
using MediatR;

namespace Gise.Search.Application.Features.Queries.Event.Request;

public sealed class SearchEventsQuery : IRequest<SearchEventsResponse>
{
    public string? Q { get; set; }

    public string? City { get; set; }

    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
}
