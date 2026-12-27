using System.Globalization;
using Gise.Catalog.Application.Caching;
using Gise.Catalog.Application.Interfaces;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Gise.Catalog.Application.Behaviors;

// Süre appsettings'ten: Cache:TtlMinutes:<grup>, yoksa Default, o da yoksa 5 dk; 0 ya da eksi kapatır.
public sealed class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : class
{
    private static readonly TimeSpan FallbackTtl = TimeSpan.FromMinutes(5);

    private readonly ICacheService _cache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CachingBehavior<TRequest, TResponse>> _logger;

    public CachingBehavior(ICacheService cache, IConfiguration configuration, ILogger<CachingBehavior<TRequest, TResponse>> logger)
    {
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ICacheableQuery query)
            return await next(cancellationToken);

        var ttl = TtlFor(query.CacheGroup);
        if (ttl <= TimeSpan.Zero)
            return await next(cancellationToken);

        var cached = await _cache.GetAsync<TResponse>(query.CacheKey, cancellationToken);
        if (cached is not null)
        {
            _logger.LogDebug("Önbellekten döndü: {Key}", query.CacheKey);
            return cached;
        }

        var response = await next(cancellationToken);

        if (response is not ICacheableResponse { CanBeCached: false })
            await _cache.SetAsync(query.CacheKey, response, ttl, cancellationToken);

        return response;
    }

    private TimeSpan TtlFor(string group)
    {
        var section = _configuration.GetSection("Cache:TtlMinutes");
        foreach (var key in new[] { group, "Default" })
        {
            if (double.TryParse(section[key], NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes))
                return TimeSpan.FromMinutes(minutes);
        }

        return FallbackTtl;
    }
}
