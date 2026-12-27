using Gise.Catalog.Application.Features.Commands.Venue.Response;
using Gise.Catalog.Domain.Enums;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Venue.Request;

public sealed class CreateVenueCommand : IRequest<CreateVenueResponse>
{
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter<VenueType>))]
    public VenueType Type { get; set; } = VenueType.Hall;

    public List<VenueSectionInput> Sections { get; set; } = [];
}
