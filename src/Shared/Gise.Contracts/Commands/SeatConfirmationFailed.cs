namespace Gise.Contracts.Commands;

public sealed class SeatConfirmationFailed
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
}
