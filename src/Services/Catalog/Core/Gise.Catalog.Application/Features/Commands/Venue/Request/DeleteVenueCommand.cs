using MediatR;

namespace Gise.Catalog.Application.Features.Commands.Venue.Request;

public sealed class DeleteVenueCommand : IRequest
{
    public Guid Id { get; set; }
}
