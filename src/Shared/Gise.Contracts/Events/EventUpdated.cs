namespace Gise.Contracts.Events;

// Etkinliğin güncel hâlini taşır (fark değil).
public sealed class EventUpdated
{
    public Guid EventId { get; set; }
    public Guid VenueId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime? SalesStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public decimal MinPrice { get; set; }

    // StartsAt'ten farklıysa etkinlik ertelenmiştir.
    public DateTime PreviousStartsAt { get; set; }
}
