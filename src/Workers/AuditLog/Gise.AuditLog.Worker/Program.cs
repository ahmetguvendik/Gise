using Gise.AuditLog.Worker;
using Gise.HealthChecks;
using Gise.Logging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("audit-log-worker");
builder.UseAppApm("audit-log-worker");

builder.Services.AddDbContext<AuditDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("Audit"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddHostedService<AuditConsumer>();
builder.Services.AddHostedService<RetentionService>();

var staleSeconds = builder.Configuration.GetRequiredSection("Health").GetValue<int>("StaleAfterSeconds");

builder.Services.AddHealthChecks()
    .AddWorkerHeartbeat(TimeSpan.FromSeconds(staleSeconds))
    .AddDbContextCheck<AuditDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.MigrateAsync();
}

app.MapAppHealthChecks();

app.Run();
