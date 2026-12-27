using System.Diagnostics;
using Gise.HealthChecks;
using Gise.Authentication;
using Gise.Catalog.Api.Authentication;
using Gise.Catalog.Api.ErrorHandling;
using Gise.Catalog.Api.GrpcServices;
using Gise.Catalog.Application;
using Gise.Catalog.Infrastructure;
using Gise.Catalog.Persistence;
using Gise.Catalog.Persistence.Contexts;
using Gise.Logging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("catalog-api");
builder.UseAppApm("catalog-api");

builder.Services.AddControllers().AddTurkishModelValidation();
builder.Services.AddGrpc();
builder.Services.AddOpenApi();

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

// gRPC ayrı şema ve kitleyle yalnızca servislere açık (bkz. tasarım 6).
builder.Services.AddInternalAuthentication(builder.Configuration);
builder.Services.AddKeycloakAuthentication(builder.Configuration).AddCatalogPolicies().AddCatalogGrpcPolicies();
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CatalogDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Açılışta bağlanılır: Redis yoksa bekleme isteklere binmesin.
_ = app.Services.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
}

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
// gRPC yalnızca iç porttan (8081); gateway'in yönlendirdiği 8080'den erişilemez.
app.MapGrpcService<CatalogGrpcService>().RequireHost("*:8081");
app.MapAppHealthChecks();

app.Run();
