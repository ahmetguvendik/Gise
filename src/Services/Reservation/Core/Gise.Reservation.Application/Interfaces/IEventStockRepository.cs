using Gise.Reservation.Domain.Entities;

namespace Gise.Reservation.Application.Interfaces;

public interface IEventStockRepository
{
    Task<EventStock?> GetByIdAsync(Guid eventId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EventSeat>> GetSeatsAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<EventSeat>> GetSeatsForUpdateAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds, CancellationToken cancellationToken);

    Task<EventStock?> GetWithSeatsAsync(Guid eventId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EventAvailability>> GetAvailabilityAsync(IReadOnlyCollection<Guid> eventIds, CancellationToken cancellationToken);
}

public sealed record EventAvailability(Guid EventId, int SeatCount, int AvailableCount);
