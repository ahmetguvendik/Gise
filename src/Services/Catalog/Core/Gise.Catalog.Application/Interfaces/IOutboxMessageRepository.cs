namespace Gise.Catalog.Application.Interfaces;

public interface IOutboxMessageRepository
{
    // Anahtar etkinlik ID'si: aynı etkinliğin olayları sırayla gider.
    Task AddCatalogEventAsync<TEvent>(Guid eventId, TEvent payload, CancellationToken cancellationToken) where TEvent : notnull;
}
