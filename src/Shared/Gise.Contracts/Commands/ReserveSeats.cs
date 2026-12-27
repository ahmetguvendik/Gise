namespace Gise.Contracts.Commands;

public sealed class ReserveSeats
{
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }

    // Müşterinin aynı etkinlikte tek tutması olur.
    public string CustomerId { get; set; } = string.Empty;
    public List<Guid> SeatIds { get; set; } = [];
}
