using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthChecks;

public static class HealthChecksBuilderExtensions
{
    // Her turun sonunda Beat() çağrılmalı.
    public static IHealthChecksBuilder AddWorkerHeartbeat(this IHealthChecksBuilder builder, TimeSpan staleAfter)
    {
        builder.Services.TryAddSingleton<WorkerHeartbeat>();

        return builder.Add(new HealthCheckRegistration(
            "worker-heartbeat",
            services => new WorkerHeartbeatHealthCheck(services.GetRequiredService<WorkerHeartbeat>(), staleAfter),
            failureStatus: null,
            tags: ["ready"]));
    }
}
