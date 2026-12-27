using Gise.Payment.Application.Interfaces;
using Gise.Payment.Infrastructure.PaymentProvider;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Payment.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        // 0009 kartının ilk denemesini hatırladığı için tek örnek.
        services.AddSingleton<IPaymentProvider, TestPaymentProvider>();

        return services;
    }
}
