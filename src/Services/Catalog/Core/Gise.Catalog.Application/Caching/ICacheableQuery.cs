namespace Gise.Catalog.Application.Caching;

// Önbelleğe alınabilen sorgu (Telgraf'taki ICacheableQuery): CachingBehavior anahtarı ve grubu buradan okur. Telgraf süreyi sorguda
// tutar; burada süre appsettings'te, ortama göre değişebilsin diye.
public interface ICacheableQuery
{
    string CacheKey { get; }

    // Önbellek grubu (bkz. CacheGroups). Süre sorguda değil appsettings'te durur: Cache:TtlMinutes:<grup> (dakika).
    string CacheGroup { get; }
}
