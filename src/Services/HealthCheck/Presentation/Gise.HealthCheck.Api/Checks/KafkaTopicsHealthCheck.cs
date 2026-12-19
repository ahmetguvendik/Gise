using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

internal sealed record KafkaTopicLimit(string Name, long MaxMessages);

// Topic'ler: beklenen topic'ler var mı (broker topic'i kendiliğinden açmaz, KAFKA_AUTO_CREATE_TOPICS_ENABLE=false; eksik
// topic yazan ve okuyan herkesin hatasıdır) ve her biri boyut eşiğinin altında mı. Boyut = topic'te şu an tutulan mesaj sayısı
// (her bölümde en yeni offset - en eski offset; saklama süresi dolup silinenler sayılmaz). Bayt değil mesaj: .NET Kafka
// istemcisi log dizini boyutunu (DescribeLogDirs) sunmuyor. Eşik aşılırsa sağlıksız: log seli ya da silinmeyen segment
// disk dolmadan görünür. Eşikler appsettings'te topic başına (Topics:N:MaxMessages), yoksa hedefin MaxMessages değeri.
internal sealed class KafkaTopicsHealthCheck : IHealthCheck
{
    private readonly KafkaConnection _connection;
    private readonly string _address;
    private readonly TimeSpan _timeout;
    private readonly IReadOnlyList<KafkaTopicLimit> _limits;

    public KafkaTopicsHealthCheck(KafkaConnection connection, string address, TimeSpan timeout, IReadOnlyList<KafkaTopicLimit> limits)
    {
        _connection = connection;
        _address = address;
        _timeout = timeout;
        _limits = limits;
    }

    // Ayar açılışta okunur: eksik ya da yanlış ayar ilk yoklamada değil uygulama başlarken hata verir.
    public static IReadOnlyList<KafkaTopicLimit> Limits(IConfigurationSection target)
    {
        var targetName = target["Name"];
        var defaultMax = target.GetValue<long?>("MaxMessages");

        var limits = target.GetSection("Topics").GetChildren().Select(topic =>
        {
            var name = topic["Name"] ?? throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: Topics içinde Name eksik.");
            var max = topic.GetValue<long?>("MaxMessages") ?? defaultMax
                ?? throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: '{name}' için MaxMessages yok (topic'te ya da hedefte verilmeli).");
            return new KafkaTopicLimit(name, max);
        }).ToList();

        return limits.Count > 0 ? limits : throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: Topics boş.");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await Task.Run(() => Measure(context.Registration.FailureStatus), cancellationToken);
        }
        catch (KafkaException ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, $"{_address} topic boyutları okunamadı: {ex.Error.Reason}.");
        }
    }

    private HealthCheckResult Measure(HealthStatus failureStatus)
    {
        var budget = Stopwatch.StartNew();
        var metadata = _connection.Admin.GetMetadata(_timeout);

        var problems = new List<string>();
        var summary = new List<string>();
        var data = new Dictionary<string, object>();

        foreach (var limit in _limits)
        {
            var topic = metadata.Topics.FirstOrDefault(candidate => candidate.Topic == limit.Name);
            if (topic is null || topic.Error.IsError)
            {
                problems.Add(topic is null ? $"{limit.Name} yok" : $"{limit.Name} okunamadı ({topic.Error.Reason})");
                continue;
            }

            var messages = 0L;
            foreach (var partition in topic.Partitions)
            {
                var watermarks = _connection.Watermarks(limit.Name, partition.PartitionId, KafkaConnection.Remaining(_timeout, budget));
                messages += Math.Max(0, watermarks.High.Value - watermarks.Low.Value);
            }

            var text = $"{Probe.Number(messages)} mesaj (eşik {Probe.Number(limit.MaxMessages)})";
            data[limit.Name] = text;

            if (messages > limit.MaxMessages)
                problems.Add($"{limit.Name} {text}");
            else
                summary.Add($"{limit.Name} {Probe.Number(messages)}/{Probe.Number(limit.MaxMessages)}");
        }

        return problems.Count > 0
            ? new HealthCheckResult(failureStatus, Probe.Problems(problems), data: data)
            : HealthCheckResult.Healthy($"{_limits.Count} topic eşiğin altında: {string.Join(", ", summary)}.", data);
    }
}
