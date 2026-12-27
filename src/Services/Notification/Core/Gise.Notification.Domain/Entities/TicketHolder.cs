using Gise.Notification.Domain.Common;

namespace Gise.Notification.Domain.Entities;

// Id: satın alanda sipariş ID'si, aktarımla alanda bilet ID'si.
public class TicketHolder : BaseEntity
{
    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    // Aktarımda azalır; sıfırsa e-posta gitmez.
    public int TicketCount { get; set; }
}
