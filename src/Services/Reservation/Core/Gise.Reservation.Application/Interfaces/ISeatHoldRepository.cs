using Gise.Reservation.Domain.Entities;

namespace Gise.Reservation.Application.Interfaces;

public interface ISeatHoldRepository
{
    Task AddAsync(SeatHold hold, CancellationToken cancellationToken);

    Task<SeatHold?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    Task<SeatHold?> GetByOrderIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);

    // Satılmışların tümü; satılmamışların yalnızca verilen andan sonra açılanları.
    Task<List<SeatHold>> GetByCustomerAsync(Guid eventId, string customerId, DateTime unsoldSince, CancellationToken cancellationToken);
}
