using System.Diagnostics;
using Gise.Authentication;
using Gise.HealthChecks;
using Gise.Logging;
using Gise.Reservation.Api.Authentication;
using Gise.Reservation.Api.ErrorHandling;
using Gise.Reservation.Api.GrpcServices;
using Gise.Reservation.Application;
using Gise.Reservation.Infrastructure;
using Gise.Reservation.Persistence;
using Gise.Reservation.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("reservation-api");
builder.UseAppApm("reservation-api");

builder.Services.AddControllers().AddTurkishModelValidation();
builder.Services.AddGrpc();

// gRPC servis token'ı ister; REST herkese açık okuma.
builder.Services.AddInternalAuthentication(builder.Configuration);
// Yalnızca bekleme sırası giriş ister.
builder.Services.AddKeycloakAuthentication(builder.Configuration).AddReservationGrpcPolicies();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Title = context.ProblemDetails.Status switch
    {
        StatusCodes.Status404NotFound when context.Exception is null => "İstenen adres bulunamadı.",
        _ => context.ProblemDetails.Title
    };
    context.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier;
});

builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ReservationDbContext>("postgres", tags: ["ready"]);

var app = builder.Build();

// Aynı anda açılan kopyalarda migration'ı EF kilitle tek kez uygular.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ReservationDbContext>().Database.MigrateAsync();
}

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
// gRPC yalnızca iç porttan (8081); gateway'in yönlendirdiği 8080'den erişilemez.
app.MapGrpcService<ReservationGrpcService>().RequireHost("*:8081");
app.MapAppHealthChecks();

app.Run();
