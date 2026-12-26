using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;
using MediatR;

namespace Gise.Reservation.Application.Features.Queries.SalesQueue.Request;

public sealed class GetSalesQueueStatusQuery : IRequest<SalesQueueStatusResponse>
{
    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
}
