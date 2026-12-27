using Gise.HealthChecks;
using Gise.Logging;
using Gise.Payment.Persistence;
using Gise.Payment.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("payment-api");
builder.UseAppApm("payment-api");

builder.Services.AddPersistenceServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<PaymentDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();
}

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.MapAppHealthChecks();

app.Run();
