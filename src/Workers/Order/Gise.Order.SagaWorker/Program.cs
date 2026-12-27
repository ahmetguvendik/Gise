using Gise.HealthChecks;
using Gise.Logging;
using Gise.Order.Application.Sagas;
using Gise.Order.Persistence;
using Gise.Order.Persistence.Contexts;
using Gise.Order.SagaWorker;
using MassTransit;
using Quartz;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("order-saga-worker");
builder.UseAppApm("order-saga-worker");

// Tabloları order-api'nin migration'ları kurar; worker migration çalıştırmaz.
builder.Services.AddPersistenceServices(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Order")
    ?? throw new InvalidOperationException("ConnectionStrings:Order ayarı eksik.");

// Zaman aşımları Order veritabanında (qrtz_*): yeniden başlatmada kaybolmaz.
builder.Services.AddQuartz(quartz =>
{
    quartz.SchedulerName = "gise-order-scheduler";
    // Aynı kimlik, çöken kopyanın tetiklenmemiş işlerinin fark edilmemesine yol açar.
    quartz.SchedulerId = "AUTO";
    quartz.UsePersistentStore(store =>
    {
        store.UseProperties = true;
        store.UsePostgres(connectionString);
        store.UseSystemTextJsonSerializer();
        store.UseClustering();
    });
});
builder.Services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);

var rabbit = builder.Configuration.GetRequiredSection("RabbitMq");
// order-api'nin yazdığından haberdar olunmaz: outbox bu aralıkla taranır.
var outboxQueryDelay = TimeSpan.FromSeconds(builder.Configuration.GetRequiredSection("Outbox").GetValue<int>("QueryDelaySeconds"));
builder.Services.AddMassTransit(x =>
{
    // MassTransit'in kullanım verisi gönderimi kapalı.
    x.DisableUsageTelemetry();

    x.SetKebabCaseEndpointNameFormatter();

    // order-api'nin outbox'a yazdıklarını da bu worker gönderir.
    x.AddEntityFrameworkOutbox<OrderDbContext>(outbox =>
    {
        outbox.UsePostgres();
        outbox.QueryDelay = outboxQueryDelay;
        outbox.UseBusOutbox();
    });

    x.AddSagaStateMachine<OrderStateMachine, OrderState>()
        .EntityFrameworkRepository(repository =>
        {
            repository.ExistingDbContext<OrderDbContext>();
            repository.UsePostgres();
        });

    x.AddPublishMessageScheduler();
    x.AddQuartzConsumers();

    x.AddConfigureEndpointsCallback((context, _, endpoint) =>
    {
        endpoint.UseMessageRetry(retry => retry.Intervals(
            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
        endpoint.UseEntityFrameworkOutbox<OrderDbContext>(context);
    });

    x.UsingRabbitMq((context, bus) =>
    {
        bus.Host(rabbit["Host"], "/", host =>
        {
            host.Username(rabbit["Username"] ?? throw new InvalidOperationException("RabbitMq:Username ayarı eksik."));
            host.Password(rabbit["Password"] ?? throw new InvalidOperationException("RabbitMq:Password ayarı eksik."));
        });
        bus.UsePublishMessageScheduler();
        bus.ConfigureEndpoints(context);
    });
});

// MassTransit kendi "ready" kontrolünü ekler: RabbitMQ yoksa hazır sayılmaz.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrderDbContext>("postgres", tags: ["ready"])
    // Etiketsiz: takılan sipariş worker'ı hazır-değil yapmaz, yalnızca /health'te görünür.
    .AddCheck<StuckOrdersHealthCheck>("takilan-siparisler");

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
