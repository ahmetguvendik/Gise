using System.Diagnostics;
using Gise.HealthChecks;
using Gise.Authentication;
using Gise.Logging;
using Gise.Order.Api.ErrorHandling;
using Gise.Order.Application;
using Gise.Order.Infrastructure;
using Gise.Order.Persistence;
using Gise.Order.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("order-api");
builder.UseAppApm("order-api");

builder.Services.AddControllers().AddTurkishModelValidation();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Title = context.ProblemDetails.Status switch
    {
        StatusCodes.Status401Unauthorized => "Bu işlem için giriş yapmalısınız.",
        StatusCodes.Status403Forbidden when context.Exception is null => "Bu işlem için yetkiniz yok.",
        StatusCodes.Status404NotFound when context.Exception is null => "İstenen adres bulunamadı.",
        _ => context.ProblemDetails.Title
    };
    context.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier;
});

builder.Services.AddKeycloakAuthentication(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);

// MassTransit kendi "ready" kontrolünü ekler: RabbitMQ yoksa hazır sayılmaz.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrderDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();
}

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapAppHealthChecks();

app.Run();
