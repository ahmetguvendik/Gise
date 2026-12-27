using Gise.HealthChecks;
using Gise.Logging;
using Gise.Order.Application;
using Gise.Order.InboxWorker;
using Gise.Order.Persistence;
using Gise.Order.Persistence.Contexts;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("order-inbox-worker");
builder.UseAppApm("order-inbox-worker");

// Tabloları order-api'nin migration'ları kurar; worker migration çalıştırmaz.
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);

// Mesaj göndermese de RabbitMQ'ya bağlanır: outbox'taki hedef adresler doğru olsun.
var rabbit = builder.Configuration.GetRequiredSection("RabbitMq");
builder.Services.AddMassTransit(x =>
{
    // MassTransit'in kullanım verisi gönderimi kapalı.
    x.DisableUsageTelemetry();

    x.AddEntityFrameworkOutbox<OrderDbContext>(outbox =>
    {
        outbox.UsePostgres();
        outbox.UseBusOutbox(bus => bus.DisableDeliveryService());
    });

    x.UsingRabbitMq((_, bus) => bus.Host(rabbit["Host"], "/", host =>
    {
        host.Username(rabbit["Username"] ?? throw new InvalidOperationException("RabbitMq:Username ayarı eksik."));
        host.Password(rabbit["Password"] ?? throw new InvalidOperationException("RabbitMq:Password ayarı eksik."));
    }));
});

builder.Services.AddHostedService<CatalogEventsConsumer>();
builder.Services.AddHostedService<Worker>();

// Tarama aralığının 4 katı: tek yavaş tur yanlış alarm üretmesin.
var pollSeconds = builder.Configuration.GetRequiredSection("Inbox").GetValue<int>("PollIntervalSeconds");

builder.Services.AddHealthChecks()
    .AddWorkerHeartbeat(TimeSpan.FromSeconds(Math.Max(30, pollSeconds * 4)))
    .AddDbContextCheck<OrderDbContext>("postgres", tags: ["ready"])
    // Dead-letter'da olay varsa Degraded: worker bozuk değil.
    .AddDbContextCheck<OrderDbContext>("dead-letters", HealthStatus.Degraded, ["ready"],
        async (db, cancellationToken) => !await db.InboxMessages.AnyAsync(m => m.IsDeadLettered, cancellationToken));

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
