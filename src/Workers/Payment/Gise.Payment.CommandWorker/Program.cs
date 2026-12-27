using Gise.HealthChecks;
using Gise.Contracts.Commands;
using Gise.Logging;
using Gise.Payment.Application;
using Gise.Payment.CommandWorker.Messaging;
using Gise.Payment.Infrastructure;
using Gise.Payment.Persistence;
using Gise.Payment.Persistence.Contexts;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("payment-command-worker");
builder.UseAppApm("payment-command-worker");

// Tabloları payment-api'nin migration'ları kurar; worker migration çalıştırmaz.
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices();

var rabbit = builder.Configuration.GetRequiredSection("RabbitMq");
builder.Services.AddMassTransit(x =>
{
    // MassTransit'in kullanım verisi gönderimi kapalı.
    x.DisableUsageTelemetry();

    x.AddEntityFrameworkOutbox<PaymentDbContext>(outbox => outbox.UsePostgres());

    x.AddConsumer<ProcessPaymentConsumer>().Endpoint(e => e.Name = Queues.ProcessPayment);
    x.AddConsumer<RefundPaymentConsumer>().Endpoint(e => e.Name = Queues.RefundPayment);

    x.AddConfigureEndpointsCallback((context, _, endpoint) =>
    {
        endpoint.UseMessageRetry(retry => retry.Intervals(
            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
        endpoint.UseEntityFrameworkOutbox<PaymentDbContext>(context);
    });

    x.UsingRabbitMq((context, bus) =>
    {
        bus.Host(rabbit["Host"], "/", host =>
        {
            host.Username(rabbit["Username"] ?? throw new InvalidOperationException("RabbitMq:Username ayarı eksik."));
            host.Password(rabbit["Password"] ?? throw new InvalidOperationException("RabbitMq:Password ayarı eksik."));
        });
        bus.ConfigureEndpoints(context);
    });
});

// MassTransit kendi "ready" kontrolünü ekler: RabbitMQ yoksa hazır sayılmaz.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<PaymentDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
