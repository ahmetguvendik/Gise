namespace Gise.Order.Application.Sagas.Messages;

public sealed class OrderCancellationRequested
{
    public Guid OrderId { get; set; }
}
