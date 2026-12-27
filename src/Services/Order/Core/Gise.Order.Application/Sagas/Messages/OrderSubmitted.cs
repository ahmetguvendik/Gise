namespace Gise.Order.Application.Sagas.Messages;

public sealed class OrderSubmitted
{
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public List<Guid> SeatIds { get; set; } = [];
}
