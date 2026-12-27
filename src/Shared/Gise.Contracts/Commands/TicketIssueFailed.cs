namespace Gise.Contracts.Commands;

public sealed class TicketIssueFailed
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
}
