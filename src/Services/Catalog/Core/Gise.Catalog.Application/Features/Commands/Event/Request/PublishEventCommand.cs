using Gise.Catalog.Application.Features.Commands.Event.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Commands.Event.Request;

public sealed class PublishEventCommand : IRequest<PublishEventResponse>
{
    public Guid EventId { get; set; }
}
