using System.Collections.Concurrent;
using System.Diagnostics;
using Confluent.Kafka;

namespace Gise.HealthCheck.Api.Checks;

// İstemcinin hata ve logları kasten susturulur: neden denetim sonucunda yazılı.
internal sealed class KafkaConnections : IDisposable
{
    private readonly ConcurrentDictionary<string, Lazy<KafkaConnection>> _connections = new();

    public KafkaConnection For(string bootstrapServers)
        => _connections.GetOrAdd(bootstrapServers, address => new Lazy<KafkaConnection>(() => new KafkaConnection(address))).Value;

    public void Dispose()
    {
        foreach (var connection in _connections.Values.Where(connection => connection.IsValueCreated))
            connection.Value.Dispose();
    }
}

internal sealed class KafkaConnection : IDisposable
{
    private const string ClientId = "gise-healthcheck";

    private readonly IConsumer<Ignore, Ignore> _reader;
    private readonly object _readerLock = new();

    public KafkaConnection(string bootstrapServers)
    {
        Admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers, ClientId = ClientId })
            .SetLogHandler((_, _) => { })
            .SetErrorHandler((_, _) => { })
            .Build();

        // group.id zorunlu ama gruba katılınmaz: Kafka'da grup oluşmaz.
        _reader = new ConsumerBuilder<Ignore, Ignore>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers,
                ClientId = ClientId,
                GroupId = ClientId,
                EnableAutoCommit = false,
                AllowAutoCreateTopics = false
            })
            .SetLogHandler((_, _) => { })
            .SetErrorHandler((_, _) => { })
            .Build();
    }

    public IAdminClient Admin { get; }

    public ConcurrentDictionary<string, GroupWatch> Groups { get; } = new();

    // Engelleyen çağrı; paralel yoklamalar sıraya konur.
    public WatermarkOffsets Watermarks(string topic, int partition, TimeSpan timeout)
    {
        lock (_readerLock)
            return _reader.QueryWatermarkOffsets(new TopicPartition(topic, partition), timeout);
    }

    // Tek süre bütçesi: takılan broker bölüm sayısı kadar zaman aşımı bekletmesin.
    public static TimeSpan Remaining(TimeSpan budget, Stopwatch clock)
    {
        var remaining = budget - clock.Elapsed;
        return remaining > TimeSpan.Zero ? remaining : throw new KafkaException(new Error(ErrorCode.Local_TimedOut, "Local: Timed out"));
    }

    public void Dispose()
    {
        _reader.Dispose();
        Admin.Dispose();
    }
}

internal sealed class GroupWatch
{
    public bool Seen { get; set; }
    public long Committed { get; set; }
    public DateTimeOffset? BadSince { get; set; }
}
