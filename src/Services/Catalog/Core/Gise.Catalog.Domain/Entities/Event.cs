using Gise.Catalog.Domain.Common;
using Gise.Catalog.Domain.Enums;

namespace Gise.Catalog.Domain.Entities;

public class Event : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    // Temel anahtar; boylar "-800.webp" gibi eklerle durur.
    public string? PosterKey { get; set; }
    public Guid VenueId { get; set; }
    public DateTime StartsAt { get; set; }
    // Boşsa yayınla açılır; doluysa alıcılar bekleme sırasından geçer.
    public DateTime? SalesStartsAt { get; set; }
    public string OrganizerId { get; set; } = string.Empty;
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public string? ReturnReason { get; set; }

    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }

    public ICollection<PriceCategory> PriceCategories { get; set; } = [];
}
