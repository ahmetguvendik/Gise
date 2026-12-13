using FluentValidation;
using Gise.Reservation.Application.Auditing;
using Gise.Reservation.Application.Behaviors;
using Gise.Reservation.Application.Features.Handlers.EventSeat.QueryHandlers;
using Gise.Reservation.Application.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gise.Reservation.Application;

public static class ServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(ServiceRegistration).Assembly));

        // Koltuk haritasını kurar; önbellek (ISeatMapCache) gerektiğinde kendi scope'unda çözer.
        services.AddScoped<EventSeatMapBuilder>();

        // Denetim kaydı en dışta: doğrulamaya takılan deneme de yazılır.
        services.AddScoped<IChangeAuditCollector, ChangeAuditCollector>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CommandLoggingBehavior<,>));

        services.AddValidatorsFromAssembly(typeof(ServiceRegistration).Assembly);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        return services;
    }
}
