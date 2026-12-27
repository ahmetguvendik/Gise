using Gise.HealthChecks;
using Gise.Logging;
using Gise.Ticket.Infrastructure;
using Gise.Ticket.InboxWorker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("ticket-inbox-worker");
builder.UseAppApm("ticket-inbox-worker");

builder.Services.AddDbContext<InboxWorkerDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Ticket"))
    .UseSnakeCaseNamingConvention());

// PDF'ler burada yeniden çizilip MinIO'ya yazılır.
builder.Services.AddInfrastructureServices();

builder.Services.AddHostedService<CatalogEventsConsumer>();
builder.Services.AddHostedService<Worker>();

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
