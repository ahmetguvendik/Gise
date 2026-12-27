using Gise.Catalog.Application.Features.Queries.Event.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Queries.Event.Request;

public sealed class GetMyEventsQuery : IRequest<IReadOnlyList<GetMyEventsResponse>>
{
    public string OrganizerId { get; set; } = string.Empty;
}
