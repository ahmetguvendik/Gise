using System.Collections.Concurrent;
using System.Diagnostics;
using Confluent.Kafka;

namespace Gise.HealthCheck.Api.Checks;

// Kafka denetimlerinin ortak bağlantıları: bootstrap adresi başına tek yönetim istemcisi ve tek "okuyucu" tüketici, ilk
// kullanımda kurulur. Her yoklamada yeniden kurulmaz (30 sn'de bir bağlantı kurup yıkmak gereksiz yük); librdkafka kopan
// bağlantıyı kendisi yeniler, Kafka geri gelince denetim kendiliğinden yeşile döner. İstemcinin kendi hata ve log
// çıktıları kasten susturulur: neden denetimin sonucunda (panel ve Slack) yazılı; bağlantı kopukken istemci her yeniden
// bağlanma denemesinde konteyner çıktısına satır yazar.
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

        // Yalnızca offset sormak için: bir gruba katılmaz, topic'e abone olmaz, offset onaylamaz. Kütüphane group.id'yi
        // zorunlu tutar; gruba hiç katılınmadığı için bu ad Kafka'da bir grup oluşturmaz.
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

    // Grup başına son yoklamadan kalan bilgi (takılma tespiti için, bkz. KafkaConsumersHealthCheck).
    public ConcurrentDictionary<string, GroupWatch> Groups { get; } = new();

    // Bölümün en eski ve en yeni offset'i; tutulan mesaj sayısı = yeni - eski. Brokere gidip gelen, engelleyen bir çağrı:
    // yoklamalar paralel geldiği için sıraya konur.
    public WatermarkOffsets Watermarks(string topic, int partition, TimeSpan timeout)
    {
        lock (_readerLock)
            return _reader.QueryWatermarkOffsets(new TopicPartition(topic, partition), timeout);
    }

    // Bir yoklamanın süre bütçesinden kalan; bitmişse zaman aşımı hatası. Bölüm bölüm sorgularken takılan bir broker
    // yoklamayı bölüm sayısı kadar zaman aşımı boyunca bekletmesin, yoklamalar üst üste yığılmasın.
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

// Bir tüketici grubunun son yoklamadaki hali: onaylı offset toplamı ve sorunlu görünmeye başladığı an. Yoklamalar
// (panel ve elle çağrı) paralel gelebilir; erişim kilitle.
internal sealed class GroupWatch
{
    public bool Seen { get; set; }
    public long Committed { get; set; }
    public DateTimeOffset? BadSince { get; set; }
}
