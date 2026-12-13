namespace Gise.Catalog.Application.Features.Queries.Venue.Response;

// Koltuklar tek tek değil, sıra başına sayı olarak döner; bir mekânda binlerce koltuk olabilir.
public sealed class GetVenueByIdResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    // VenueType adı (Hall, Theater, ConcertHall, Amphitheater, Arena): istemci 3D görünümü buna göre kurar.
    public string Type { get; set; } = string.Empty;

    // Etkinliği olan mekânın düzeni değişmez, mekân silinemez.
    public bool HasEvents { get; set; }
    public List<VenueSectionResponse> Sections { get; set; } = [];
}

public sealed class VenueSectionResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;

    // SectionZone adı ve kat (0 = zemin); yalnızca 3D görünümü belirler.
    public string Zone { get; set; } = string.Empty;
    public int Level { get; set; }
    public List<VenueRowResponse> Rows { get; set; } = [];
}

public sealed class VenueRowResponse
{
    public string Row { get; set; } = string.Empty;
    public int SeatCount { get; set; }
}
