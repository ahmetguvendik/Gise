using System.Diagnostics;
using Gise.HealthChecks;
using Gise.Logging;
using Gise.Search.Api.ErrorHandling;
using Gise.Search.Application;
using Gise.Search.Infrastructure;
using Gise.Search.Infrastructure.Elasticsearch;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("search-api");
builder.UseAppApm("search-api");

builder.Services.AddControllers().AddTurkishModelValidation();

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
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddCheck<ElasticsearchHealthCheck>("elasticsearch", tags: ["ready"]);

var app = builder.Build();

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();
app.MapAppHealthChecks();

app.Run();
