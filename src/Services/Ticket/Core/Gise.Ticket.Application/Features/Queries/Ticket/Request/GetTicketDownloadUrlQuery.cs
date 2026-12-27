using Gise.Ticket.Application.Features.Queries.Ticket.Response;
using MediatR;

namespace Gise.Ticket.Application.Features.Queries.Ticket.Request;

public sealed class GetTicketDownloadUrlQuery : IRequest<GetTicketDownloadUrlResponse>
{
    public Guid TicketId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
}
