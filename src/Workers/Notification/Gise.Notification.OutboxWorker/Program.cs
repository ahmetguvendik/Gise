using Gise.Logging;
using Gise.Notification.OutboxWorker;
using Gise.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("notification-outbox-worker");
builder.UseAppApm("notification-outbox-worker");

builder.Services.AddDbContext<OutboxWorkerDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Notification"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddHostedService<Worker>();

// Tarama aralığının 4 katı: tek yavaş tur yanlış alarm üretmesin.
var pollSeconds = builder.Configuration.GetRequiredSection("Outbox").GetValue<int>("PollIntervalSeconds");

builder.Services.AddHealthChecks()
    .AddWorkerHeartbeat(TimeSpan.FromSeconds(Math.Max(30, pollSeconds * 4)))
    .AddDbContextCheck<OutboxWorkerDbContext>("postgres", tags: ["ready"])
    // Dead-letter'da olay varsa Degraded: worker bozuk değil.
    .AddDbContextCheck<OutboxWorkerDbContext>("dead-letters", HealthStatus.Degraded, ["ready"],
        async (db, cancellationToken) => !await db.OutboxMessages.AnyAsync(m => m.IsDeadLettered, cancellationToken));

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
