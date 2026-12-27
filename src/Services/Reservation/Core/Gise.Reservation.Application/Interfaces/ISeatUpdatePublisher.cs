using Gise.Contracts.Realtime;

namespace Gise.Reservation.Application.Interfaces;

// Kalıcı değil: yayınlanamazsa loglanır, iş bozulmaz.
public interface ISeatUpdatePublisher
{
    Task PublishAsync(Guid eventId, IReadOnlyCollection<Guid> seatIds, SeatState state);
}
