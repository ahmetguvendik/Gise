namespace Gise.Ticket.Application.Features.Queries.Ticket.Response;

public sealed class GetGateEventsResponse
{
    public Guid EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    public DateTime OpensAt { get; set; }
    public DateTime ClosesAt { get; set; }

    public int TicketCount { get; set; }
    public int CheckedInCount { get; set; }
}
