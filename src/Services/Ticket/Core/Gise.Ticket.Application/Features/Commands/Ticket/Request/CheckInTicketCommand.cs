using Gise.Ticket.Application.Features.Commands.Ticket.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Ticket.Application.Features.Commands.Ticket.Request;

public sealed class CheckInTicketCommand : IRequest<CheckInTicketResponse>
{
    public string Code { get; set; } = string.Empty;

    public Guid EventId { get; set; }

    [JsonIgnore]
    public string StaffId { get; set; } = string.Empty;
}
