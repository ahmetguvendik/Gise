using Gise.Reservation.Domain.Common;
using Gise.Reservation.Domain.Enums;

namespace Gise.Reservation.Domain.Entities;

// Tutulamadan kapanan siparişe koltuksuz "Released" kaydı yazılır.
public class SeatHold : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }

    // Keycloak sub.
    public string CustomerId { get; set; } = string.Empty;

    public List<Guid> SeatIds { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public HoldStatus Status { get; set; } = HoldStatus.Active;
}
