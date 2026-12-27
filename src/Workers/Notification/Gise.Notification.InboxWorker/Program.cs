using Gise.Contracts.Events;
using Gise.HealthChecks;
using Gise.Logging;
using Gise.Notification.Infrastructure;
using Gise.Notification.InboxWorker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("notification-inbox-worker");
builder.UseAppApm("notification-inbox-worker");

builder.Services.AddDbContext<InboxWorkerDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Notification"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddInfrastructureServices();

// AddHostedService aynı türü bir kez kaydeder: tüketiciler doğrudan eklenir.
builder.Services.AddSingleton<IHostedService>(sp =>
    ActivatorUtilities.CreateInstance<KafkaEventsConsumer>(sp, Kafka.CatalogEventsTopic, "Catalog"));
builder.Services.AddSingleton<IHostedService>(sp =>
    ActivatorUtilities.CreateInstance<KafkaEventsConsumer>(sp, Kafka.TicketEventsTopic, "Ticket"));
builder.Services.AddSingleton<IHostedService>(sp =>
    ActivatorUtilities.CreateInstance<KafkaEventsConsumer>(sp, Kafka.CampaignEventsTopic, "Campaign"));
builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<CampaignSender>();

// Tarama aralığının 4 katı: tek yavaş tur yanlış alarm üretmesin.
var pollSeconds = builder.Configuration.GetRequiredSection("Inbox").GetValue<int>("PollIntervalSeconds");

builder.Services.AddHealthChecks()
    .AddWorkerHeartbeat(TimeSpan.FromSeconds(Math.Max(30, pollSeconds * 4)))
    .AddDbContextCheck<InboxWorkerDbContext>("postgres", tags: ["ready"])
    // Dead-letter'da olay varsa Degraded: worker bozuk değil.
    .AddDbContextCheck<InboxWorkerDbContext>("dead-letters", HealthStatus.Degraded, ["ready"],
        async (db, cancellationToken) => !await db.InboxMessages.AnyAsync(m => m.IsDeadLettered, cancellationToken));

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
