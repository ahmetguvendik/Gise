namespace Gise.Contracts.Commands;

public sealed class PaymentFailed
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }

    public string Reason { get; set; } = string.Empty;
}
