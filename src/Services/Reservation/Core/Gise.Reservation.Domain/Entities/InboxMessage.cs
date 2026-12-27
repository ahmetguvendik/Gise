using Gise.Reservation.Domain.Common;

namespace Gise.Reservation.Domain.Entities;

// MessageId tekil: aynı mesaj ikinci kez kaydedilmez.
public class InboxMessage : BaseEntity
{
    public string MessageId { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    // Aynı anahtarın olayları sırayla işlenir.
    public string Key { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public string? TraceParent { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public string? Error { get; set; }
    public bool IsDeadLettered { get; set; }
}
