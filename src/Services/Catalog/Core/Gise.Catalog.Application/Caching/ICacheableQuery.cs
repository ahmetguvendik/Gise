namespace Gise.Catalog.Application.Caching;

public interface ICacheableQuery
{
    string CacheKey { get; }

    string CacheGroup { get; }
}
