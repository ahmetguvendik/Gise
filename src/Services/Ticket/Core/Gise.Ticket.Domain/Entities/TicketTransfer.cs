using Gise.Ticket.Domain.Common;
using Gise.Ticket.Domain.Enums;

namespace Gise.Ticket.Domain.Entities;

public class TicketTransfer : BaseEntity
{
    public Guid TicketId { get; set; }
    public Guid EventId { get; set; }

    public string FromCustomerId { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;

    public string ToEmail { get; set; } = string.Empty;

    public TicketTransferStatus Status { get; set; } = TicketTransferStatus.Pending;

    public string? ToCustomerId { get; set; }

    public DateTime? RespondedAt { get; set; }

    // xmin: kabul ile geri alma aynı anda gelirse yalnızca biri geçer.
    public uint Version { get; set; }
}
