using Gise.Catalog.Application.Features.Commands.Venue.Response;
using Gise.Catalog.Domain.Enums;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Venue.Request;

// Mekân, bölümleri ve sıralarıyla tek istekte oluşturulur; koltuklar sıra tanımından üretilir.
public sealed class CreateVenueCommand : IRequest<CreateVenueResponse>
{
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    // Yalnızca 3D görünümü belirler; gönderilmezse düz salon.
    [JsonConverter(typeof(JsonStringEnumConverter<VenueType>))]
    public VenueType Type { get; set; } = VenueType.Hall;

    public List<VenueSectionInput> Sections { get; set; } = [];
}
