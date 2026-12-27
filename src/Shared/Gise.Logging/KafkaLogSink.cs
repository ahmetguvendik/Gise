using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Elastic.CommonSchema.Serilog;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;

namespace Gise.Logging;

// Asla fırlatmaz ve bekletmez; kendi hataları SelfLog'a (ILogger'a yazmak sonsuz döngü olurdu).
internal sealed class KafkaLogSink : IBatchedLogEventSink, IDisposable
{
    private readonly IProducer<Null, string> _producer;
    private readonly EcsTextFormatter _formatter = new();
    private readonly string _topic;
    private readonly string _auditTopic;

    public KafkaLogSink(string bootstrapServers, string topic, string auditTopic, int partitions, TimeSpan retention, TimeSpan auditRetention)
    {
        _topic = topic;
        _auditTopic = auditTopic;

        _producer = new ProducerBuilder<Null, string>(new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            // Kafka yokken bellek şişmesin: kuyruk dolunca olay düşer.
            QueueBufferingMaxMessages = 100_000,
            MessageTimeoutMs = 10_000,
            // Log kaybı göze alınır: onay beklenmez.
            Acks = Acks.None,
            LingerMs = 50,
            CompressionType = CompressionType.Lz4
        })
            .SetErrorHandler((_, e) => SelfLog.WriteLine("Kafka log sink hatası: {0}", e.Reason))
            // İşleyici verilmezse librdkafka, Kafka kapalıyken stderr'i log'a boğuyor.
            .SetLogHandler((_, message) => SelfLog.WriteLine("Kafka log sink: {0}", message.Message))
            .Build();

        // Otomatik topic kapalı: her process açılışta oluşturmayı dener, uygulamayı bekletmez.
        _ = EnsureTopicsAsync(bootstrapServers, partitions, retention, auditRetention);
    }

    private async Task EnsureTopicsAsync(string bootstrapServers, int partitions, TimeSpan retention, TimeSpan auditRetention)
    {
        try
        {
            using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers })
                .SetLogHandler((_, message) => SelfLog.WriteLine("Kafka log sink: {0}", message.Message))
                .Build();

            try
            {
                await admin.CreateTopicsAsync(new[] { _topic, _auditTopic }.Distinct().Select(name => new TopicSpecification
                {
                    Name = name,
                    NumPartitions = partitions,
                    ReplicationFactor = 1,
                    // Denetim topic'i daha uzun saklanır: okuyanlardan biri günlerce kapalıyken satır kaybolmasın.
                    Configs = new Dictionary<string, string> { ["retention.ms"] = ((long)(name == _auditTopic ? auditRetention : retention).TotalMilliseconds).ToString() }
                }));
            }
            catch (CreateTopicsException ex) when (ex.Results.All(r => r.Error.Code is ErrorCode.TopicAlreadyExists or ErrorCode.NoError))
            {
            }

            // Topic daha kısa saklamayla açılmış olabilir: süre her açılışta ayara eşitlenir.
            if (_auditTopic != _topic)
            {
                await admin.IncrementalAlterConfigsAsync(new Dictionary<ConfigResource, List<ConfigEntry>>
                {
                    [new ConfigResource { Type = ResourceType.Topic, Name = _auditTopic }] =
                    [
                        new ConfigEntry
                        {
                            Name = "retention.ms",
                            Value = ((long)auditRetention.TotalMilliseconds).ToString(),
                            IncrementalOperation = AlterConfigOpType.Set
                        }
                    ]
                });
            }
        }
        catch (Exception ex)
        {
            SelfLog.WriteLine("Log topic'i oluşturulamadı: {0}", ex.Message);
        }
    }

    public Task EmitBatchAsync(IReadOnlyCollection<LogEvent> batch)
    {
        foreach (var logEvent in batch)
        {
            try
            {
                var payload = new StringWriter();
                _formatter.Format(logEvent, payload);
                _producer.Produce(_topic, new Message<Null, string> { Value = payload.ToString() });
            }
            catch (ProduceException<Null, string> ex)
            {
                SelfLog.WriteLine("Log olayı düşürüldü: {0}", ex.Error.Reason);
            }
            catch (Exception ex)
            {
                SelfLog.WriteLine("Log olayı biçimlendirilemedi: {0}", ex);
            }
        }

        return Task.CompletedTask;
    }

    public static bool IsHumanAudit(LogEvent logEvent) =>
        logEvent.Properties.TryGetValue("event.dataset", out var dataset)
        && dataset is ScalarValue { Value: "gise.audit" }
        && logEvent.Properties.ContainsKey("actor.id");

    public void Dispose()
    {
        try
        {
            _producer.Flush(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            SelfLog.WriteLine("Kafka log sink kapatılırken hata: {0}", ex);
        }
        finally
        {
            _producer.Dispose();
        }
    }
}
