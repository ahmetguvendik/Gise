using Gise.Ticket.Application.Features.Queries.Ticket.Response;
using MediatR;

namespace Gise.Ticket.Application.Features.Queries.Ticket.Request;

public sealed class GetGateEventsQuery : IRequest<IReadOnlyList<GetGateEventsResponse>>
{
}
