namespace Gise.Order.Application.Interfaces;

public interface ICatalogClient
{
    Task<EventSummary> GetEventSummaryAsync(Guid eventId, CancellationToken cancellationToken);
}

public sealed record EventSummary(string Title, DateTime StartsAt, string VenueName, string City);
