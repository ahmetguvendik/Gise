using Gise.HealthChecks;
using Gise.Logging;
using Gise.Notification.Persistence;
using Gise.Notification.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("notification-api");
builder.UseAppApm("notification-api");

builder.Services.AddPersistenceServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<NotificationDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.MapAppHealthChecks();

app.Run();
