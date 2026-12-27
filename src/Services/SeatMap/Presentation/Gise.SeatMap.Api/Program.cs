using Gise.HealthChecks;
using Gise.Logging;
using Gise.SeatMap.Api.Hubs;
using Gise.SeatMap.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("seatmap-api");
builder.UseAppApm("seatmap-api");

builder.Services.AddSignalR();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddHostedService<SeatUpdatesRelay>();

builder.Services.AddHealthChecks()
    .AddCheck<RedisHealthCheck>("redis", tags: ["ready"]);

var app = builder.Build();

// En başta: hata yanıtları da loglansın.
app.UseAppRequestLogging();

app.MapHub<SeatMapHub>("/hubs/seatmap");
app.MapAppHealthChecks();

app.Run();
