using Confluent.Kafka;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

// Kafka brokeri: TCP bağlantısı değil gerçek bir metadata isteği (Kafka'nın kendi hazırlık probu da broker API'sine soruyor)
// ve hiçbir bölümün liderinin eksik olmaması. Port açıkken broker işlevsiz olabilir (açılışta, kontrolcü sorununda); TCP
// kontrolü o durumda yeşil kalırdı. Lider atanmamış bölüme yazılamaz ve oradan okunamaz.
internal sealed class KafkaHealthCheck : IHealthCheck
{
    private readonly KafkaConnection _connection;
    private readonly string _address;
    private readonly TimeSpan _timeout;

    public KafkaHealthCheck(KafkaConnection connection, string address, TimeSpan timeout)
    {
        _connection = connection;
        _address = address;
        _timeout = timeout;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await Task.Run(() => _connection.Admin.GetMetadata(_timeout), cancellationToken);

            if (metadata.Brokers.Count == 0)
                return new HealthCheckResult(context.Registration.FailureStatus, $"{_address} yanıt verdi ama kümede broker görünmüyor.");

            var broken = new List<string>();
            foreach (var topic in metadata.Topics)
            {
                if (topic.Error.IsError)
                    broken.Add(topic.Topic);
                else
                    broken.AddRange(topic.Partitions.Where(partition => partition.Leader < 0).Select(partition => $"{topic.Topic}[{partition.PartitionId}]"));
            }

            if (broken.Count > 0)
                return new HealthCheckResult(context.Registration.FailureStatus, $"Lideri olmayan bölüm var: {Probe.Problems(broken)}.");

            var topics = metadata.Topics.Count(topic => !topic.Topic.StartsWith("__", StringComparison.Ordinal));
            return HealthCheckResult.Healthy($"{_address} yanıt veriyor: {metadata.Brokers.Count} broker, {topics} topic, bütün bölümlerin lideri var.");
        }
        catch (KafkaException ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, $"{_address} metadata alınamadı: {ex.Error.Reason}.");
        }
    }
}
