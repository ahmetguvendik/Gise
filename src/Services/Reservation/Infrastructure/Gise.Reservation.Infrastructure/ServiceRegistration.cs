using Gise.Reservation.Application.Interfaces;
using Gise.Reservation.Infrastructure.Caching;
using Gise.Reservation.Infrastructure.Locking;
using Gise.Reservation.Infrastructure.Realtime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Gise.Reservation.Infrastructure.Queueing;

namespace Gise.Reservation.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Redis açılışta yoksa uygulama yine açılır, bağlantı arkada kurulur.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(configuration.GetRequiredSection("Redis")["Connection"]
                ?? throw new InvalidOperationException("Redis:Connection ayarı eksik."));
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<ISeatLockService, RedisSeatLockService>();
        services.AddSingleton<ISalesQueue, RedisSalesQueue>();
        services.AddSingleton<ISeatUpdatePublisher, RedisSeatUpdatePublisher>();
        services.AddSingleton<ISeatMapCache, SeatMapCache>();

        return services;
    }
}
