namespace Gise.Ticket.Application.Features.Commands.TicketTransfer.Response;

public sealed class AcceptTicketTransferResponse
{
    public Guid TicketId { get; set; }

    public string Code { get; set; } = string.Empty;
}
