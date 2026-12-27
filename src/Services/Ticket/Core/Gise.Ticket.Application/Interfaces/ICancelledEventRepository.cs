namespace Gise.Ticket.Application.Interfaces;

public interface ICancelledEventRepository
{
    Task<bool> ExistsAsync(Guid eventId, CancellationToken cancellationToken);
}
