using Gise.Authentication;
using Gise.Contracts.Grpc.Catalog;
using Gise.Contracts.Grpc.Reservation;
using Gise.HealthChecks;
using Gise.Logging;
using Gise.Search.Infrastructure;
using Gise.Search.Infrastructure.Elasticsearch;
using Gise.Search.SyncWorker;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppLogging("search-sync-worker");
builder.UseAppApm("search-sync-worker");

var catalogGrpcUrl = builder.Configuration.GetRequiredSection("Catalog")["GrpcUrl"]
    ?? throw new InvalidOperationException("Catalog:GrpcUrl ayarı eksik.");
builder.Services.AddGrpcClient<CatalogGrpc.CatalogGrpcClient>(options => options.Address = new Uri(catalogGrpcUrl))
    .AddServiceToken(builder.Configuration);

var reservationGrpcUrl = builder.Configuration.GetRequiredSection("Reservation")["GrpcUrl"]
    ?? throw new InvalidOperationException("Reservation:GrpcUrl ayarı eksik.");
builder.Services.AddGrpcClient<ReservationGrpc.ReservationGrpcClient>(options => options.Address = new Uri(reservationGrpcUrl))
    .AddServiceToken(builder.Configuration);

builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddHostedService<Worker>();

// Yenileme aralığının 2 katı: tek yavaş tur yanlış alarm üretmesin.
var intervalSeconds = builder.Configuration.GetRequiredSection("Sync").GetValue<int>("IntervalSeconds");

builder.Services.AddHealthChecks()
    .AddWorkerHeartbeat(TimeSpan.FromSeconds(intervalSeconds * 2))
    .AddCheck<ElasticsearchHealthCheck>("elasticsearch", tags: ["ready"]);

var app = builder.Build();

app.MapAppHealthChecks();

app.Run();
