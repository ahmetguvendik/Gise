using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

public static class LogPipelineChecks
{
    // Log hattı test satırı: yazıcı (arka plan servisi) ve Elasticsearch'te doğrulayan kontrol. Kontrol hata oranıyla aynı etiketi
    // taşır: panelde "hata-orani" kaleminin altında görünür, çünkü korudukları şey aynı: hata uyarısının güvenilirliği.
    // AddInfrastructureChecks'ten sonra çağrılır (aynı HTTP istemcisini kullanır). Ayarlar Alerting:LogPipeline'dan.
    public static IServiceCollection AddLogPipelineCheck(this IServiceCollection services, IConfiguration configuration)
    {
        var elasticsearch = configuration.GetRequiredSection("Elasticsearch");
        var logPipeline = configuration.GetRequiredSection("Alerting:LogPipeline");

        var url = elasticsearch["Url"] ?? throw new InvalidOperationException("Elasticsearch:Url ayarı eksik.");
        var indexPattern = logPipeline["IndexPattern"] ?? throw new InvalidOperationException("Alerting:LogPipeline:IndexPattern ayarı eksik.");
        var interval = TimeSpan.FromSeconds(logPipeline.GetValue<int>("TestLineIntervalSeconds"));
        var maxAge = TimeSpan.FromSeconds(logPipeline.GetValue<int>("MaxAgeSeconds"));

        // MaxAge, test satırı aralığından büyük olmalı: aksi halde iki test satırı arasında kontrol yanlış alarm verir.
        if (interval <= TimeSpan.Zero || maxAge <= interval)
            throw new InvalidOperationException("Alerting:LogPipeline: MaxAgeSeconds, TestLineIntervalSeconds'tan büyük olmalı (ikisi de sıfırdan büyük).");

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new LogPipelineTestLine(provider.GetRequiredService<ILogger<LogPipelineTestLine>>(), interval, provider.GetRequiredService<TimeProvider>()));
        services.AddHostedService(provider => provider.GetRequiredService<LogPipelineTestLine>());

        services.AddHealthChecks().Add(new HealthCheckRegistration(
            "log-hatti",
            provider => new LogPipelineHealthCheck(
                provider.GetRequiredService<IHttpClientFactory>(),
                provider.GetRequiredService<LogPipelineTestLine>(),
                url,
                indexPattern,
                maxAge,
                elasticsearch["Username"],
                elasticsearch["Password"]),
            HealthStatus.Unhealthy,
            tags: [InfrastructureChecks.ErrorRateTag],
            timeout: TimeSpan.FromSeconds(10)));

        return services;
    }
}
