using Gise.Ticket.Application.Features.Queries.TicketTransfer.Response;
using MediatR;

namespace Gise.Ticket.Application.Features.Queries.TicketTransfer.Request;

public sealed class GetIncomingTransfersQuery : IRequest<IReadOnlyList<GetIncomingTransfersResponse>>
{
    public string Email { get; set; } = string.Empty;
    public bool EmailVerified { get; set; }
}
