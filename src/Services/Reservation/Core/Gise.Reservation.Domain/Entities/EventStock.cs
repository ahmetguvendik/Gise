using Gise.Reservation.Domain.Common;

namespace Gise.Reservation.Domain.Entities;

// Satışa açılan etkinlik. Catalog'dan EventPublished gelince oluşur; Id, Catalog'daki etkinliğin ID'sidir.
public class EventStock : BaseEntity
{
    public DateTime StartsAt { get; set; }

    // Satışın açılacağı an; boşsa stok kurulur kurulmaz açıktır. Doluysa koltuk tutmak için bekleme sırasından geçmek gerekir.
    public DateTime? SalesStartsAt { get; set; }

    // EventCancelled gelince dolar; satış durur.
    public DateTime? CancelledAt { get; set; }

    public ICollection<EventSeat> Seats { get; set; } = [];
}
