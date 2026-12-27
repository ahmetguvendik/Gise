namespace Gise.Catalog.Application.Features.Queries.Venue.Response;

public sealed class GetAllVenuesResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;
    public int SectionCount { get; set; }
    public int SeatCount { get; set; }

    public bool HasEvents { get; set; }
}
