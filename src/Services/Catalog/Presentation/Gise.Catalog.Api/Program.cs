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

// Loglar Kafka üzerinden Elasticsearch'e, izler Elastic APM'e (bkz. tasarım 8).
builder.UseAppLogging("catalog-api");
builder.UseAppApm("catalog-api");

// Model bağlama aşamasındaki 400'ler de Türkçe ve aynı biçimde (ErrorHandling/ModelValidationResponses).
builder.Services.AddControllers().AddTurkishModelValidation();
builder.Services.AddGrpc();
builder.Services.AddOpenApi();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    // Gövdesiz 401/403/404 yanıtları da Türkçe başlıklı ProblemDetails olarak döner.
    context.ProblemDetails.Title = context.ProblemDetails.Status switch
    {
        StatusCodes.Status401Unauthorized => "Bu işlem için giriş yapmalısınız.",
        StatusCodes.Status403Forbidden when context.Exception is null => "Bu işlem için yetkiniz yok.",
        StatusCodes.Status404NotFound when context.Exception is null => "İstenen adres bulunamadı.",
        _ => context.ProblemDetails.Title
    };
    context.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier;
});

// gRPC (8081) servisler arası token ister: ayrı şema ve ayrı kitle (bkz. tasarım 6); REST uçları kullanıcı token'ıyla çalışır.
builder.Services.AddInternalAuthentication(builder.Configuration);
builder.Services.AddKeycloakAuthentication(builder.Configuration).AddCatalogPolicies().AddCatalogGrpcPolicies();
builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CatalogDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Redis bağlantısı ilk istekte değil açılışta kurulur: Redis yoksa bekleme (en çok ConnectTimeout) isteklere binmesin.
_ = app.Services.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();

// Şema açılışta migration'larla güncellenir. Aynı anda açılan kopyalar için EF Core
// veritabanında kilit alır; migration'lar sırayla ve bir kez uygulanır.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
}

// Her istek için tek satır (bkz. tasarım 8); en başta: hata yanıtları da yazılır.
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
