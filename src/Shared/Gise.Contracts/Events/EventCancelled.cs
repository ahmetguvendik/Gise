namespace Gise.Contracts.Events;

public sealed class EventCancelled
{
    public Guid EventId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CancelledAt { get; set; }
}
