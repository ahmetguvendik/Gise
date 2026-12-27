using Elastic.CommonSchema.Serilog;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Configuration;
using Serilog.Extensions.Hosting;

namespace Gise.Logging;

public static class LoggingExtensions
{
    // Konsol hep açık: Kafka ya da Elasticsearch çökse de "docker compose logs" çalışır.
    public static void UseAppLogging(this IHostApplicationBuilder builder, string serviceName)
    {
        builder.Services.AddHttpContextAccessor();

        var logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .Enrich.With<TraceEnricher>()
            .Enrich.With(new UserEnricher(new HttpContextAccessor()))
            .Enrich.WithProperty("service.name", serviceName)
            .Enrich.WithProperty("service.environment", builder.Environment.EnvironmentName)
            .WriteTo.Console(new EcsTextFormatter());

        AddKafkaSink(logger, builder.Configuration);

        Log.Logger = logger.CreateLogger();

        builder.Logging.ClearProviders();
        // dispose: kapanışta bekleyen loglar da gönderilsin.
        builder.Logging.AddSerilog(Log.Logger, dispose: true);

        var diagnosticContext = new DiagnosticContext(Log.Logger);
        builder.Services.AddSingleton(diagnosticContext);
        builder.Services.AddSingleton<IDiagnosticContext>(diagnosticContext);
    }

    // Kafka ayarı yoksa sink kurulmaz; Kafka'sız çalışılabilsin.
    private static void AddKafkaSink(LoggerConfiguration logger, IConfiguration configuration)
    {
        var kafka = configuration.GetSection("Logging:Kafka");
        var bootstrapServers = kafka["BootstrapServers"];
        if (string.IsNullOrWhiteSpace(bootstrapServers))
            return;

        // Ayarsız process'in logu kaybolmaz, API akışında görünür.
        var auditTopic = kafka["AuditTopic"] ?? "logs.audit";
        var sink = new KafkaLogSink(
            bootstrapServers,
            kafka["Topic"] ?? "logs.api",
            auditTopic,
            kafka.GetValue("Partitions", 3),
            TimeSpan.FromHours(kafka.GetValue("RetentionHours", 24)),
            TimeSpan.FromHours(kafka.GetValue("AuditRetentionHours", 168)));

        logger.WriteTo.Logger(other => other
            .Filter.ByExcluding(KafkaLogSink.IsHumanAudit)
            .WriteTo.Sink(sink, new BatchingOptions
            {
                BatchSizeLimit = kafka.GetValue("BatchSize", 500),
                BufferingTimeLimit = TimeSpan.FromSeconds(kafka.GetValue("FlushSeconds", 2)),
                // Log kaybı, isteklerin yavaşlamasından iyidir.
                QueueLimit = kafka.GetValue("QueueLimit", 10_000),
                EagerlyEmitFirstEvent = false
            }));

        logger.WriteTo.Logger(audit => audit
            .Filter.ByIncludingOnly(KafkaLogSink.IsHumanAudit)
            .WriteTo.Sink(new AuditKafkaSink(bootstrapServers, auditTopic)));
    }
}
