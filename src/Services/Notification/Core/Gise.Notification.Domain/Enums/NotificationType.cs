namespace Gise.Notification.Domain.Enums;

public enum NotificationType
{
    // ReferenceId: sipariş.
    TicketsIssued,

    // ReferenceId: etkinlik.
    EventCancelled,

    // ReferenceId: Kafka mesaj kimliği (her erteleme ayrı bildirim).
    EventRescheduled,

    // ReferenceId: aktarım.
    TicketTransferOffered,

    // ReferenceId: aktarım.
    TicketTransferAccepted
}
