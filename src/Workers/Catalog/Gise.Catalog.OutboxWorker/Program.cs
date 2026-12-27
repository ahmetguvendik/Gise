using Gise.Catalog.OutboxWorker;
using Gise.HealthChecks;
using Gise.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("catalog-outbox-worker");
builder.UseAppApm("catalog-outbox-worker");

builder.Services.AddDbContext<OutboxWorkerDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Catalog"))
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
