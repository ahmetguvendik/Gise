namespace Gise.Catalog.Application.Interfaces;

public interface IVenueRepository
{
    Task AddAsync(Domain.Entities.Venue venue, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<Domain.Entities.Venue?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Domain.Entities.Venue>> GetAllAsync(CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, (int SectionCount, int SeatCount)>> GetLayoutStatsAsync(CancellationToken cancellationToken);

    Task<Domain.Entities.Venue?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<Domain.Entities.Venue?> GetWithLayoutForUpdateAsync(Guid id, CancellationToken cancellationToken);

    void Remove(Domain.Entities.Venue venue);

    Task<IReadOnlyList<Domain.Entities.Section>> GetSectionsAsync(Guid venueId, CancellationToken cancellationToken);

    Task<Domain.Entities.Venue?> GetWithLayoutAsync(Guid id, CancellationToken cancellationToken);
}
