using Gise.HealthChecks;
using Gise.Contracts.Commands;
using Gise.Logging;
using Gise.Ticket.Application;
using Gise.Ticket.CommandWorker.Messaging;
using Gise.Ticket.Infrastructure;
using Gise.Ticket.Persistence;
using Gise.Ticket.Persistence.Contexts;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("ticket-command-worker");
builder.UseAppApm("ticket-command-worker");

// Tabloları ticket-api'nin migration'ları kurar; worker migration çalıştırmaz.
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices();

var rabbit = builder.Configuration.GetRequiredSection("RabbitMq");
builder.Services.AddMassTransit(x =>
{
    // MassTransit'in kullanım verisi gönderimi kapalı.
    x.DisableUsageTelemetry();

    x.AddEntityFrameworkOutbox<TicketDbContext>(outbox => outbox.UsePostgres());

    x.AddConsumer<IssueTicketsConsumer>().Endpoint(e => e.Name = Queues.IssueTickets);

    x.AddConfigureEndpointsCallback((context, _, endpoint) =>
    {
        endpoint.UseMessageRetry(retry => retry.Intervals(
            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
        endpoint.UseEntityFrameworkOutbox<TicketDbContext>(context);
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
    .AddDbContextCheck<TicketDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
