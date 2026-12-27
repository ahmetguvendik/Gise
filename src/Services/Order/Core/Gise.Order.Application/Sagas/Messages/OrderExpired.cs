namespace Gise.Order.Application.Sagas.Messages;

public sealed class OrderExpired
{
    public Guid OrderId { get; set; }
}
