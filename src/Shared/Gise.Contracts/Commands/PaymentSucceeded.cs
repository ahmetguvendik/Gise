namespace Gise.Contracts.Commands;

public sealed class PaymentSucceeded
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
}
