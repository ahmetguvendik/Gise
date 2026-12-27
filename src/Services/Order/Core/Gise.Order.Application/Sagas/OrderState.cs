using MassTransit;

namespace Gise.Order.Application.Sagas;

public sealed class OrderState : SagaStateMachineInstance
{
    // Siparişin ID'si.
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = string.Empty;

    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;

    // Reservation'ın bildirdiği toplam; Payment'a bu tutar gider.
    public decimal Amount { get; set; }

    public Guid? PaymentId { get; set; }

    public Guid? ExpiryTokenId { get; set; }
}
