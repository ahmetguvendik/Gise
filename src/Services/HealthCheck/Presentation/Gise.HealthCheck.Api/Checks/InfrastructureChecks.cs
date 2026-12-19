using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

public static class InfrastructureChecks
{
    // /health/infrastructure ve /health/error-rate bu etiketlerle ayrılır: panelde ve Slack'te "altyapı" ile "hata oranı"
    // ayrı kalemler.
    public const string InfrastructureTag = "infrastructure";
    public const string ErrorRateTag = "error-rate";

    // Altyapı bileşenleri ve hata oranı, appsettings'teki Infrastructure ve Alerting bölümlerinden. Hedefler ayarda olduğu
    // için orkestratör değişince (Kubernetes servis adları) yalnızca ayar değişir. Vital olmayan bileşen (log ve izleme
    // altyapısı) düşünce Degraded: sistem çalışır, panelde sarı görünür, Slack'e yazılmaz.
    // Türler: tcp, http, elasticsearch ve Kafka için üç derin denetim: kafka (broker), kafka-topics (topic'ler ve boyut eşiği),
    // kafka-consumers (tüketici grupları: üye, gecikme, takılma). Üçü aynı Kafka bağlantısını paylaşır.
    public static IServiceCollection AddInfrastructureChecks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(Probe.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<KafkaConnections>();

        var infrastructure = configuration.GetRequiredSection("Infrastructure");
        var timeout = TimeSpan.FromSeconds(infrastructure.GetValue<int>("TimeoutSeconds"));
        var elasticsearch = configuration.GetRequiredSection("Elasticsearch");

        var builder = services.AddHealthChecks();

        foreach (var target in infrastructure.GetRequiredSection("Targets").GetChildren())
        {
            var name = target["Name"] ?? throw new InvalidOperationException("Infrastructure:Targets: Name eksik.");
            var type = target["Type"] ?? throw new InvalidOperationException($"Infrastructure:Targets:{name}: Type eksik.");
            var address = target["Address"] ?? throw new InvalidOperationException($"Infrastructure:Targets:{name}: Address eksik.");
            var failureStatus = target.GetValue("Vital", true) ? HealthStatus.Unhealthy : HealthStatus.Degraded;
            var accepted = target.GetSection("AcceptedStatuses").Get<int[]>() ?? [];

            // Kafka denetimlerinin eşikleri açılışta okunur: eksik ayar ilk yoklamada değil uygulama başlarken hata verir.
            var topicLimits = type == "kafka-topics" ? KafkaTopicsHealthCheck.Limits(target) : [];
            var groupLimits = type == "kafka-consumers" ? KafkaConsumersHealthCheck.Limits(target) : [];
            var stallAfter = type == "kafka-consumers" ? KafkaConsumersHealthCheck.StallAfter(target) : TimeSpan.Zero;

            builder.Add(new HealthCheckRegistration(
                name,
                provider => type switch
                {
                    "tcp" => new TcpHealthCheck(address, timeout),
                    "http" => new HttpHealthCheck(provider.GetRequiredService<IHttpClientFactory>(), address, accepted),
                    "elasticsearch" => new ElasticsearchClusterHealthCheck(
                        provider.GetRequiredService<IHttpClientFactory>(), address, elasticsearch["Username"], elasticsearch["Password"]),
                    "kafka" => new KafkaHealthCheck(provider.GetRequiredService<KafkaConnections>().For(address), address, timeout),
                    "kafka-topics" => new KafkaTopicsHealthCheck(provider.GetRequiredService<KafkaConnections>().For(address), address, timeout, topicLimits),
                    "kafka-consumers" => new KafkaConsumersHealthCheck(
                        provider.GetRequiredService<KafkaConnections>().For(address), address, timeout, groupLimits, stallAfter,
                        provider.GetService<TimeProvider>() ?? TimeProvider.System),
                    _ => throw new InvalidOperationException(
                        $"Infrastructure:Targets:{name}: bilinmeyen tür '{type}' (tcp, http, elasticsearch, kafka, kafka-topics, kafka-consumers).")
                },
                failureStatus,
                tags: [InfrastructureTag],
                timeout: timeout + TimeSpan.FromSeconds(3)));
        }

        var errorRate = configuration.GetRequiredSection("Alerting:ErrorRate");
        builder.Add(new HealthCheckRegistration(
            "hata-orani",
            provider => new ErrorRateHealthCheck(
                provider.GetRequiredService<IHttpClientFactory>(),
                elasticsearch["Url"] ?? throw new InvalidOperationException("Elasticsearch:Url ayarı eksik."),
                errorRate["IndexPattern"] ?? throw new InvalidOperationException("Alerting:ErrorRate:IndexPattern ayarı eksik."),
                errorRate.GetValue<int>("WindowMinutes"),
                errorRate.GetValue<int>("Threshold"),
                elasticsearch["Username"],
                elasticsearch["Password"]),
            HealthStatus.Unhealthy,
            tags: [ErrorRateTag],
            timeout: TimeSpan.FromSeconds(10)));

        return services;
    }
}
