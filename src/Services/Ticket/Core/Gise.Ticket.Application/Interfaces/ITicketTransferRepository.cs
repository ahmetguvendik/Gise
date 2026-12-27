using Gise.Ticket.Domain.Entities;

namespace Gise.Ticket.Application.Interfaces;

public interface ITicketTransferRepository
{
    Task AddAsync(TicketTransfer transfer, CancellationToken cancellationToken);

    Task<TicketTransfer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<TicketTransfer?> GetPendingForTicketAsync(Guid ticketId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketTransfer>> GetPendingForTicketsAsync(IReadOnlyCollection<Guid> ticketIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<(TicketTransfer Transfer, Domain.Entities.Ticket Ticket)>> GetAcceptedFromCustomerAsync(
        string customerId, Guid? orderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<(TicketTransfer Transfer, Domain.Entities.Ticket Ticket)>> GetPendingForEmailAsync(string email, CancellationToken cancellationToken);
}
