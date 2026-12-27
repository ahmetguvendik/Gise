using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Gise.Logging;

public static class ApmExtensions
{
    // Saga komutları APM'de kaybolmasın diye MassTransit Activity'leri örneklenir (TransactionSampleRate 1).
    private static readonly ActivityListener MassTransitSampler = new()
    {
        ShouldListenTo = source => source.Name == "MassTransit",
        Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
    };

    private static int _samplerRegistered;

    // En düşük öncelikli varsayılanlar: appsettings ve ortam değişkeni ezer.
    public static void UseAppApm(this IHostApplicationBuilder builder, string serviceName)
    {
        // Testler birden çok host kurabilir: dinleyici bir kez eklenir.
        if (Interlocked.Exchange(ref _samplerRegistered, 1) == 0)
            ActivitySource.AddActivityListener(MassTransitSampler);

        builder.Configuration.Sources.Insert(0, new MemoryConfigurationSource
        {
            InitialData = new Dictionary<string, string?>
            {
                ["ElasticApm:ServiceName"] = serviceName,
                ["ElasticApm:ServerUrl"] = "http://apm-server:8200",
                ["ElasticApm:Environment"] = builder.Environment.EnvironmentName,

                // Bulut ortamı yok: ajan AWS, Azure ve GCP meta veri uçlarını yoklamasın.
                ["ElasticApm:CloudProvider"] = "none",

                // Sağlık yoklamaları kaydedilse işlemlerin çoğunu oluştururdu.
                ["ElasticApm:TransactionIgnoreUrls"] = "/health*",

                // Npgsql izleri EF Core'unkilerin kopyası, APM verisinin %95'iydi; yalnızca Quartz sorguları görünmez.
                ["ElasticApm:OpenTelemetryBridgeDeniedActivitySources"] = "Npgsql",

                // Varsayılanlar ve *cookie*: liste değişirse varsayılanlar da yazılmalı, yoksa kaybolur.
                ["ElasticApm:SanitizeFieldNames"] =
                    "password, passwd, pwd, secret, *key, *token*, *session*, *credit*, *card*, *auth*, *cookie*, *principal*"
            }
        });

        builder.Services.AddAllElasticApm();
    }
}
