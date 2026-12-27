namespace Gise.Contracts.Events;

// Koltuklar olayda yok; Catalog'un gRPC ucundan (GetEventSeats) alınır.
public sealed class EventPublished
{
    public Guid EventId { get; set; }
    public Guid VenueId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime? SalesStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }
}
