using System.Text.Json;
using Gise.Catalog.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Gise.Catalog.Infrastructure.Caching;

// Redis yoksa devre açılır, istekler veritabanından döner (RedisTimeoutException, TimeoutException'dan türer).
public sealed class RedisCacheService : ICacheService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly TimeSpan _circuitOpenDuration;
    private long _skipUntilTicks;

    public RedisCacheService(IConnectionMultiplexer redis, ILogger<RedisCacheService> logger, IConfiguration configuration)
    {
        _redis = redis;
        _logger = logger;
        _circuitOpenDuration = TimeSpan.FromSeconds(configuration.GetValue("Redis:CircuitOpenSeconds", 10));
    }

    private bool IsCircuitOpen => Interlocked.Read(ref _skipUntilTicks) > DateTime.UtcNow.Ticks;

    private void OpenCircuit(Exception ex, string operation, string key)
    {
        Interlocked.Exchange(ref _skipUntilTicks, DateTime.UtcNow.Add(_circuitOpenDuration).Ticks);
        _logger.LogWarning(ex, "Önbellek erişilemiyor ({Operation}: {Key}); {Seconds} sn atlanacak.", operation, key, _circuitOpenDuration.TotalSeconds);
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        if (IsCircuitOpen)
            return null;

        try
        {
            var value = await _redis.GetDatabase().StringGetAsync(key);
            if (value.IsNullOrEmpty)
                return null;

            // RedisValue iki türe de dönüşüyor; tür açık yazılır.
            return JsonSerializer.Deserialize<T>((string)value!, SerializerOptions);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            if (ex is JsonException) _logger.LogWarning(ex, "Önbellekteki kayıt çözümlenemedi: {Key}", key);
            else OpenCircuit(ex, "okuma", key);
            return null;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken = default) where T : class
    {
        if (IsCircuitOpen)
            return;

        try
        {
            await _redis.GetDatabase().StringSetAsync(key, JsonSerializer.Serialize(value, SerializerOptions), duration);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            if (ex is JsonException) _logger.LogWarning(ex, "Önbelleğe yazılamadı: {Key}", key);
            else OpenCircuit(ex, "yazma", key);
        }
    }

    // Silme devre kesiciye bakmaz: silinemeyen anahtar bayat veri demek.
    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => RemoveAsync([key], cancellationToken);

    public async Task RemoveAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default)
    {
        if (keys.Count == 0)
            return;

        try
        {
            await _redis.GetDatabase().KeyDeleteAsync(keys.Select(key => (RedisKey)key).ToArray());
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            OpenCircuit(ex, "silme (kayıt TTL dolana kadar eski kalabilir)", string.Join(", ", keys));
        }
    }
}
