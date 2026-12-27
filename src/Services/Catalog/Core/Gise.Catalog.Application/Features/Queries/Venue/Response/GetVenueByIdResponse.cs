namespace Gise.Catalog.Application.Features.Queries.Venue.Response;

public sealed class GetVenueByIdResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public bool HasEvents { get; set; }
    public List<VenueSectionResponse> Sections { get; set; } = [];
}

public sealed class VenueSectionResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public string Zone { get; set; } = string.Empty;
    public int Level { get; set; }
    public List<VenueRowResponse> Rows { get; set; } = [];
}

public sealed class VenueRowResponse
{
    public string Row { get; set; } = string.Empty;
    public int SeatCount { get; set; }
}
