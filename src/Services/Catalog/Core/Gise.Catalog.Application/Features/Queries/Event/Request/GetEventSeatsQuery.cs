using Gise.Catalog.Application.Features.Queries.Event.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Queries.Event.Request;

public sealed class GetEventSeatsQuery : IRequest<GetEventSeatsResponse>
{
    public Guid EventId { get; set; }
}
