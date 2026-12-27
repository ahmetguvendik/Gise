namespace Gise.Contracts.Events;

public sealed class TicketTransferred
{
    public Guid TransferId { get; set; }
    public Guid TicketId { get; set; }
    // İade yine satın alanın siparişine yapılır.
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }

    public string FromCustomerId { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;

    public string ToCustomerId { get; set; } = string.Empty;
    public string ToEmail { get; set; } = string.Empty;
    public string ToName { get; set; } = string.Empty;

    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }
}
