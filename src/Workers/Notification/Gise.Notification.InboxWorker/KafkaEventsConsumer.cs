using System.Text;
using Confluent.Kafka;
using Gise.Contracts.Events;
using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.InboxWorker;

// Bir topic'in olaylarını Kafka'dan okuyup inbox'a yazar, sonra offset'i onaylar (bkz. tasarım 2.2). Notification iki
// topic dinler (catalog.events, ticket.events); her biri kendi tüketicisi ve tüketici grubuyla (Telgraf'taki gibi).
// Inbox'ı aynı process'teki Worker işler.
public sealed class KafkaEventsConsumer : BackgroundService
{
    // Kapanma sinyalinin en geç ne kadar sürede fark edileceği; ayar değeri değil.
    private static readonly TimeSpan PollTimeout = TimeSpan.FromSeconds(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KafkaEventsConsumer> _logger;
    private readonly string _topic;
    private readonly string _bootstrapServers;
    private readonly string _consumerGroup;
    private readonly TimeSpan _errorBackoff;
    private readonly TimeSpan _rejoinTimeout;

    // groupKey: appsettings'teki Kafka:ConsumerGroups altındaki ad.
    public KafkaEventsConsumer(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<KafkaEventsConsumer> logger, string topic, string groupKey)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _topic = topic;

        var kafka = configuration.GetRequiredSection("Kafka");
        _bootstrapServers = kafka["BootstrapServers"] ?? throw new InvalidOperationException("Kafka:BootstrapServers ayarı eksik.");
        _consumerGroup = kafka.GetRequiredSection("ConsumerGroups")[groupKey]
            ?? throw new InvalidOperationException($"Kafka:ConsumerGroups:{groupKey} ayarı eksik.");
        _errorBackoff = TimeSpan.FromSeconds(kafka.GetValue<int>("ErrorBackoffSeconds"));

        // 0 ya da eksik ayar tüketiciyi her turda yeniden kurardı; açılışta düşsün.
        var rejoinSeconds = kafka.GetValue<int>("RejoinTimeoutSeconds");
        if (rejoinSeconds <= 0)
            throw new InvalidOperationException("Kafka:RejoinTimeoutSeconds ayarı eksik ya da 0.");
        _rejoinTimeout = TimeSpan.FromSeconds(rejoinSeconds);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consume() bloklayan bir çağrı; uygulamanın açılışını tutmasın.
        await Task.Yield();

        // ConsumeAsync gruptan düşen tüketiciyi bırakıp döner; kapanma istenmedikçe yenisi kurulur.
        while (!stoppingToken.IsCancellationRequested)
            await ConsumeAsync(stoppingToken);
    }

    // Bir tüketici kurar; kapanma istenene ya da gruptan düşene kadar okur. Gruptan düşme: Kafka kısa süre yanıt vermeyince
    // grup oturumu zaman aşımına uğrar, üye gruptan atılır ve kendiliğinden geri dönmeyebilir; tüketici hata vermeden boşta
    // kalır, sağlık kontrolü de görmez (ticket.events tüketicisi bir saat mesaj okumadı). Bölüm ataması _rejoinTimeout
    // boyunca boş kalırsa tüketici bırakılır.
    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = _bootstrapServers,
            GroupId = _consumerGroup,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            // Offset yalnızca mesaj inbox'a yazıldıktan sonra onaylanır.
            EnableAutoCommit = false
        }).Build();

        consumer.Subscribe(_topic);
        _logger.LogInformation("Kafka tüketicisi başladı: {Topic}", _topic);

        // Topic yokluğu her turda yeniden loglanmasın.
        var topicMissingLogged = false;
        DateTime? withoutAssignmentSince = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            if (consumer.Assignment.Count > 0)
            {
                withoutAssignmentSince = null;
                topicMissingLogged = false;
            }
            else if (!topicMissingLogged)
            {
                // Topic yokken atama olmaması beklenen durum; o zaman süre sayılmaz.
                withoutAssignmentSince ??= DateTime.UtcNow;
                if (DateTime.UtcNow - withoutAssignmentSince.Value > _rejoinTimeout)
                {
                    _logger.LogWarning("'{Topic}' tüketicisi {Seconds} sn'dir hiçbir bölüme atanmadı (grup oturumu düşmüş olabilir); yeniden kuruluyor.",
                        _topic, (int)_rejoinTimeout.TotalSeconds);
                    break;
                }
            }

            ConsumeResult<string, string>? result = null;
            try
            {
                result = consumer.Consume(PollTimeout);
                if (result is null)
                    continue;

                await SaveToInboxAsync(result, stoppingToken);

                // Inbox'a yazıldıktan sonra: arada çökülürse mesaj yeniden gelir, inbox tekrarı yakalar.
                consumer.Commit(result);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (ConsumeException ex) when (ex.Error.Code == ErrorCode.UnknownTopicOrPart)
            {
                if (!topicMissingLogged)
                {
                    _logger.LogInformation("'{Topic}' topic'i henüz yok; olayı yayan servis açana kadar beklenecek.", _topic);
                    topicMissingLogged = true;
                }

                await Task.Delay(_errorBackoff, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kafka mesajı inbox'a yazılamadı.");

                // Okuma konumu bellekte ilerledi; geri sarılmazsa yazılamayan mesaj yeniden başlatılana kadar atlanırdı.
                if (result is not null)
                    consumer.Seek(result.TopicPartitionOffset);

                await Task.Delay(_errorBackoff, stoppingToken);
            }
        }

        try
        {
            consumer.Close();
        }
        catch (Exception ex)
        {
            // Kafka yanıt vermiyorsa kapanış da başarısız olabilir; yeni tüketici yine kurulur.
            _logger.LogWarning(ex, "Kafka tüketicisi kapatılamadı.");
        }
    }

    private async Task SaveToInboxAsync(ConsumeResult<string, string> result, CancellationToken cancellationToken)
    {
        var headers = result.Message.Headers;
        // message-id başlığı olmayan mesaj için konumu tekil kimlik sayılır.
        var messageId = ReadHeader(headers, Kafka.MessageIdHeader)
            ?? $"{result.Topic}:{result.Partition.Value}:{result.Offset.Value}";

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InboxWorkerDbContext>();

        if (await db.InboxMessages.AnyAsync(m => m.MessageId == messageId, cancellationToken))
        {
            _logger.LogInformation("Tekrar gelen mesaj atlandı: {MessageId}", messageId);
            return;
        }

        db.InboxMessages.Add(new InboxMessage
        {
            MessageId = messageId,
            Topic = result.Topic,
            Type = ReadHeader(headers, Kafka.TypeHeader) ?? string.Empty,
            Key = result.Message.Key ?? string.Empty,
            Payload = result.Message.Value,
            TraceParent = ReadHeader(headers, Kafka.TraceParentHeader)
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? ReadHeader(Headers? headers, string name)
        => headers is not null && headers.TryGetLastBytes(name, out var bytes) ? Encoding.UTF8.GetString(bytes) : null;
}
