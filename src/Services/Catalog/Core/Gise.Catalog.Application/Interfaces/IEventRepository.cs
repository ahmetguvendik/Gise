namespace Gise.Catalog.Application.Interfaces;

public interface IEventRepository
{
    Task AddAsync(Domain.Entities.Event entity, CancellationToken cancellationToken);
    void Remove(Domain.Entities.Event entity);
    Task<Domain.Entities.Event?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Domain.Entities.Event?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> AnyForVenueAsync(Guid venueId, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetVenueIdsWithEventsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetIdsByVenueAsync(Guid venueId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Event>> GetByOrganizerAsync(string organizerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Event>> GetPendingReviewAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Domain.Entities.Event>> GetUpcomingPublishedPageAsync(DateTime from, int skip, int take, CancellationToken cancellationToken);
}
