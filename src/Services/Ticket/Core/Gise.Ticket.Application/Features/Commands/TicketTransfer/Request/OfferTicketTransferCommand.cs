using System.Text.Json.Serialization;
using Gise.Ticket.Application.Features.Commands.TicketTransfer.Response;
using MediatR;

namespace Gise.Ticket.Application.Features.Commands.TicketTransfer.Request;

public sealed class OfferTicketTransferCommand : IRequest<OfferTicketTransferResponse>
{
    public string Email { get; set; } = string.Empty;

    [JsonIgnore]
    public Guid TicketId { get; set; }

    [JsonIgnore]
    public string CustomerId { get; set; } = string.Empty;

    [JsonIgnore]
    public string CustomerEmail { get; set; } = string.Empty;

    [JsonIgnore]
    public string CustomerName { get; set; } = string.Empty;
}
