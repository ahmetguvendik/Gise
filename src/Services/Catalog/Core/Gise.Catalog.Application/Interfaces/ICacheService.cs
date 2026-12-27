namespace Gise.Catalog.Application.Interfaces;

// Redis'e ulaşılamazsa sessizce atlanır.
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class;

    Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken = default) where T : class;

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);
}
