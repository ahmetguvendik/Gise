using Gise.Reservation.Domain.Entities;

namespace Gise.Reservation.Application.Interfaces;

public interface ISeatHoldRepository
{
    Task AddAsync(SeatHold hold, CancellationToken cancellationToken);

    // Salt okunur.
    Task<SeatHold?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    // Değişiklikler izlenir.
    Task<SeatHold?> GetByOrderIdForUpdateAsync(Guid orderId, CancellationToken cancellationToken);

    // Salt okunur. Müşterinin bu etkinlikteki satılmış tutmalarının tümü; satılmamışların yalnızca verilen andan sonra açılanları.
    Task<List<SeatHold>> GetByCustomerAsync(Guid eventId, string customerId, DateTime unsoldSince, CancellationToken cancellationToken);
}
