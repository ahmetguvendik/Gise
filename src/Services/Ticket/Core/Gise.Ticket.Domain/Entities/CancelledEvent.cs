using Gise.Ticket.Domain.Common;

namespace Gise.Ticket.Domain.Entities;

// Sonradan gelen IssueTickets bilet çıkarmasın diye saklanır.
public class CancelledEvent : BaseEntity
{
    public DateTime CancelledAt { get; set; }
}
