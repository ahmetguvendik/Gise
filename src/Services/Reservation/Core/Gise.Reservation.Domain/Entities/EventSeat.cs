using Gise.Reservation.Domain.Common;
using Gise.Reservation.Domain.Enums;

namespace Gise.Reservation.Domain.Entities;

// Kalıcı gerçek bu tablo; Redis kilidi yalnızca hızlı katman.
public class EventSeat : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid SeatId { get; set; }

    // Catalog'dan kopya: satış Catalog'a sormadan çalışsın.
    public Guid SectionId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }

    public decimal Price { get; set; }

    public SeatStatus Status { get; set; } = SeatStatus.Available;
    public Guid? HoldId { get; set; }

    // xmin: eşzamanlı ikinci değişiklik çakışma alır.
    public uint Version { get; set; }
}
