using Gise.Notification.Application.Interfaces;
using Gise.Notification.Application.UnitOfWorks;
using Gise.Notification.Persistence.Contexts;
using Gise.Notification.Persistence.Repositories;
using Gise.Notification.Persistence.UnitOfWorks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Notification.Persistence;

public static class ServiceRegistration
{
    public static IServiceCollection AddPersistenceServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<NotificationDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString("Notification"))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ICampaignRepository, CampaignRepository>();
        services.AddScoped<ICampaignSubscriberRepository, CampaignSubscriberRepository>();
        services.AddScoped<IOutboxMessageRepository, OutboxMessageRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
