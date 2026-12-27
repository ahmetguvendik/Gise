namespace Gise.Search.Domain.Documents;

public sealed class EventDocument
{
    public Guid Id { get; set; }
    public Guid VenueId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    // UTC.
    public DateTime StartsAt { get; set; }
    public decimal MinPrice { get; set; }

    public string? PosterKey { get; set; }

    public int? SeatCount { get; set; }
    public int? AvailableCount { get; set; }
}
