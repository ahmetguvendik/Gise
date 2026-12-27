using Gise.Authentication;
using Gise.Contracts.Grpc.Catalog;
using Gise.Order.Application.Interfaces;
using Gise.Order.Infrastructure.Grpc;
using Gise.Order.Persistence.Contexts;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Order.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var catalogGrpcUrl = configuration.GetRequiredSection("Catalog")["GrpcUrl"]
            ?? throw new InvalidOperationException("Catalog:GrpcUrl ayarı eksik.");
        services.AddGrpcClient<CatalogGrpc.CatalogGrpcClient>(options => options.Address = new Uri(catalogGrpcUrl))
            .AddServiceToken(configuration);
        services.AddScoped<ICatalogClient, CatalogClient>();

        // Mesaj göndermese de RabbitMQ'ya bağlanır: outbox'taki hedef adresler doğru olsun.
        var rabbit = configuration.GetRequiredSection("RabbitMq");
        services.AddMassTransit(x =>
        {
            // MassTransit'in kullanım verisi gönderimi kapalı.
            x.DisableUsageTelemetry();

            x.AddEntityFrameworkOutbox<OrderDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox(bus => bus.DisableDeliveryService());
            });

            x.UsingRabbitMq((_, bus) => bus.Host(rabbit["Host"], "/", host =>
            {
                host.Username(rabbit["Username"] ?? throw new InvalidOperationException("RabbitMq:Username ayarı eksik."));
                host.Password(rabbit["Password"] ?? throw new InvalidOperationException("RabbitMq:Password ayarı eksik."));
            }));
        });

        return services;
    }
}
