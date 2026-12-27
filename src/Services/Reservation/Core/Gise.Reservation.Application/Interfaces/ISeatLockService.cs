namespace Gise.Reservation.Application.Interfaces;

public interface ISeatLockService
{
    // Ya hepsi ya hiçbiri; siparişin kendi kilidi engel sayılmaz.
    Task<SeatLockResult> TryLockAsync(Guid eventId, string customerId, IReadOnlyCollection<Guid> seatIds, Guid orderId, TimeSpan duration);

    // Kilit bu siparişteyse ya da boşsa yeniden alınır; başkasındaysa false.
    Task<bool> TryClaimAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds, Guid orderId, TimeSpan duration);

    Task ReleaseAsync(Guid eventId, string customerId, IReadOnlyCollection<Guid> seatIds, Guid orderId);

    Task<IReadOnlySet<Guid>> GetLockedSeatIdsAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds);
}

public enum SeatLockResult
{
    Locked,
    SeatTaken,
    UserAlreadyHolding
}
