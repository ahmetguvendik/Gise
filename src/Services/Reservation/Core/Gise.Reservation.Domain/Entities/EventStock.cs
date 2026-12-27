using Gise.Reservation.Domain.Common;

namespace Gise.Reservation.Domain.Entities;

// Id, Catalog'daki etkinliğin ID'sidir.
public class EventStock : BaseEntity
{
    public DateTime StartsAt { get; set; }

    // Boşsa hemen açık; doluysa bekleme sırasından geçilir.
    public DateTime? SalesStartsAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public ICollection<EventSeat> Seats { get; set; } = [];
}
