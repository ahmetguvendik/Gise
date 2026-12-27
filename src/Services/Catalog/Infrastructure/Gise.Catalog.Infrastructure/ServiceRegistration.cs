using Gise.Catalog.Application.Interfaces;
using Gise.Catalog.Infrastructure.Caching;
using Gise.Catalog.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Gise.Catalog.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IStorageService, S3StorageService>();

        // Redis yoksa beklenmez (FailFast, kısa zaman aşımı); istek veritabanından sürer.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var redis = configuration.GetRequiredSection("Redis");
            var options = ConfigurationOptions.Parse(redis["Connection"] ?? throw new InvalidOperationException("Redis:Connection ayarı eksik."));
            options.AbortOnConnectFail = false;
            options.BacklogPolicy = BacklogPolicy.FailFast;
            var timeout = redis.GetValue("CommandTimeoutMilliseconds", 500);
            options.ConnectTimeout = 2000;
            options.SyncTimeout = timeout;
            options.AsyncTimeout = timeout;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<ICacheService, RedisCacheService>();

        return services;
    }
}
