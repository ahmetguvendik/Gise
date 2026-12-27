namespace Gise.Ticket.Application.Interfaces;

public interface ITicketRepository
{
    Task AddRangeAsync(IEnumerable<Domain.Entities.Ticket> tickets, CancellationToken cancellationToken);

    Task<bool> AnyForOrderAsync(Guid orderId, CancellationToken cancellationToken);

    Task<bool> AnyActiveForSeatsAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds, CancellationToken cancellationToken);

    Task<Domain.Entities.Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Domain.Entities.Ticket?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    // Kod normalize edilmiş olmalı (bkz. TicketCode).
    Task<Domain.Entities.Ticket?> GetByCodeAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Ticket>> GetByCustomerAsync(string customerId, Guid? orderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<GateEvent>> GetGateEventsAsync(DateTime startsFrom, DateTime startsTo, CancellationToken cancellationToken);

    // Tek komut: iki kapıda aynı anda okutulursa yalnızca biri true alır.
    Task<bool> TryCheckInAsync(Guid id, string staffId, DateTime checkedInAt, CancellationToken cancellationToken);

    Task CancelAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record GateEvent(
    Guid EventId, string EventTitle, DateTime EventStartsAt, string VenueName, string City, int TicketCount, int CheckedInCount);
