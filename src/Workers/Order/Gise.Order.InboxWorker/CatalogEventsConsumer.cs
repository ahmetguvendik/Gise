using System.Text;
using Confluent.Kafka;
using Gise.Contracts.Events;
using Gise.Order.Domain.Entities;
using Gise.Order.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Gise.Order.InboxWorker;

public sealed class CatalogEventsConsumer : BackgroundService
{
    // Kapanma en geç bu sürede fark edilir; ayar değeri değil.
    private static readonly TimeSpan PollTimeout = TimeSpan.FromSeconds(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CatalogEventsConsumer> _logger;
    private readonly string _bootstrapServers;
    private readonly string _consumerGroup;
    private readonly TimeSpan _errorBackoff;
    private readonly TimeSpan _rejoinTimeout;

    public CatalogEventsConsumer(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<CatalogEventsConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var kafka = configuration.GetRequiredSection("Kafka");
        _bootstrapServers = kafka["BootstrapServers"] ?? throw new InvalidOperationException("Kafka:BootstrapServers ayarı eksik.");
        _consumerGroup = kafka["ConsumerGroup"] ?? throw new InvalidOperationException("Kafka:ConsumerGroup ayarı eksik.");
        _errorBackoff = TimeSpan.FromSeconds(kafka.GetValue<int>("ErrorBackoffSeconds"));

        // 0 ya da eksik ayar tüketiciyi her turda yeniden kurardı: açılışta düşsün.
        var rejoinSeconds = kafka.GetValue<int>("RejoinTimeoutSeconds");
        if (rejoinSeconds <= 0)
            throw new InvalidOperationException("Kafka:RejoinTimeoutSeconds ayarı eksik ya da 0.");
        _rejoinTimeout = TimeSpan.FromSeconds(rejoinSeconds);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consume() bloklar; uygulamanın açılışını tutmasın.
        await Task.Yield();

        while (!stoppingToken.IsCancellationRequested)
            await ConsumeAsync(stoppingToken);
    }

    // Gruptan atılan tüketici hata vermeden boşta kalabilir: atama uzun süre boşsa yenisi kurulur.
    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = _bootstrapServers,
            GroupId = _consumerGroup,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        }).Build();

        consumer.Subscribe(Kafka.CatalogEventsTopic);
        _logger.LogInformation("Kafka tüketicisi başladı: {Topic}", Kafka.CatalogEventsTopic);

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
                // Topic yokken atama olmaması beklenen durum; süre sayılmaz.
                withoutAssignmentSince ??= DateTime.UtcNow;
                if (DateTime.UtcNow - withoutAssignmentSince.Value > _rejoinTimeout)
                {
                    _logger.LogWarning("'{Topic}' tüketicisi {Seconds} sn'dir hiçbir bölüme atanmadı (grup oturumu düşmüş olabilir); yeniden kuruluyor.",
                        Kafka.CatalogEventsTopic, (int)_rejoinTimeout.TotalSeconds);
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

                // Inbox'a yazımdan sonra: çökülürse mesaj yeniden gelir, inbox tekrarı yakalar.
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
                    _logger.LogInformation("'{Topic}' topic'i henüz yok; Catalog ilk olayı gönderene kadar beklenecek.", Kafka.CatalogEventsTopic);
                    topicMissingLogged = true;
                }

                await Task.Delay(_errorBackoff, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kafka mesajı inbox'a yazılamadı.");

                // Geri sarılmazsa yazılamayan mesaj yeniden başlatılana kadar atlanırdı.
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
            // Kapanış da başarısız olabilir; yeni tüketici yine kurulur.
            _logger.LogWarning(ex, "Kafka tüketicisi kapatılamadı.");
        }
    }

    private async Task SaveToInboxAsync(ConsumeResult<string, string> result, CancellationToken cancellationToken)
    {
        var headers = result.Message.Headers;
        // message-id başlığı yoksa mesajın konumu tekil kimlik sayılır.
        var messageId = ReadHeader(headers, Kafka.MessageIdHeader)
            ?? $"{result.Topic}:{result.Partition.Value}:{result.Offset.Value}";

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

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
