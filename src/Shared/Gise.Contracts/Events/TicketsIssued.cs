namespace Gise.Contracts.Events;

// Commands.TicketsIssued'dan ayrı: o yalnızca Order'a giden cevaptır.
public sealed class TicketsIssued
{
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;

    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public List<IssuedTicket> Tickets { get; set; } = [];
}

public sealed class IssuedTicket
{
    public string SectionName { get; set; } = string.Empty;
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }
}
