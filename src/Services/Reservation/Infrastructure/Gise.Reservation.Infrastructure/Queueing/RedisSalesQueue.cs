using System.Security.Cryptography;
using Gise.Reservation.Application.Interfaces;
using StackExchange.Redis;

namespace Gise.Reservation.Infrastructure.Queueing;

// Etkinlik başına sıralı küme "queue:{etkinlik}": üye müşteri, puan sıradaki yeri. Satış açılmadan gelenler [0,1)
// arasında rastgele puan alır (kura), sonradan gelenler 1 + geçen saniye; böylece kurayla dizilenler hep öndedir.
public sealed class RedisSalesQueue : ISalesQueue
{
    // NX: sırada yeri olan yeniden gelince yeri değişmez.
    private const string JoinScript = @"
        redis.call('ZADD', KEYS[1], 'NX', ARGV[2], ARGV[1])
        redis.call('EXPIREAT', KEYS[1], ARGV[3])
        return redis.call('ZRANK', KEYS[1], ARGV[1])";

    private readonly IConnectionMultiplexer _redis;

    public RedisSalesQueue(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<long> JoinAsync(Guid eventId, string customerId, DateTime salesStartsAt, DateTime now, DateTime keepUntil)
    {
        var score = now < salesStartsAt
            ? RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue
            : 1 + (now - salesStartsAt).TotalSeconds;

        return (long)await _redis.GetDatabase().ScriptEvaluateAsync(
            JoinScript,
            [Key(eventId)],
            [customerId, score, new DateTimeOffset(keepUntil, TimeSpan.Zero).ToUnixTimeSeconds()]);
    }

    public Task<long?> GetRankAsync(Guid eventId, string customerId)
        => _redis.GetDatabase().SortedSetRankAsync(Key(eventId), customerId);

    private static string Key(Guid eventId) => $"queue:{eventId}";
}
