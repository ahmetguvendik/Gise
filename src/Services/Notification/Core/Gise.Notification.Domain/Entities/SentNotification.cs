using Gise.Notification.Domain.Common;
using Gise.Notification.Domain.Enums;

namespace Gise.Notification.Domain.Entities;

// (ReferenceId, Type, RecipientId) tekil: aynı olay ikinci bildirim göndermez.
public class SentNotification : BaseEntity
{
    public NotificationType Type { get; set; }
    public string RecipientId { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;

    public Guid ReferenceId { get; set; }
}
