using Gise.Catalog.Application.Features.Commands.Venue.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Venue.Request;

public sealed class UpdateVenueCommand : IRequest<UpdateVenueResponse>
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
}
