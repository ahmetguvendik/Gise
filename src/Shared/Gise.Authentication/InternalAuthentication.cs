using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Authentication;

// Ayrı şema ve kitle: kullanıcı token'ı gRPC'yi, servis token'ı REST uçlarını çağıramaz.
public static class InternalAuthentication
{
    public const string Scheme = "Internal";
    public const string DefaultAudience = "gise-internal";

    public static IServiceCollection AddInternalAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication()
            .AddJwtBearer(Scheme, options => KeycloakAuthentication.Configure(options, configuration, "InternalAudience", DefaultAudience));
        return services;
    }

    // Şema policy'nin içinde: [Authorize]'da ayrıca belirtmek gerekmez.
    public static AuthorizationBuilder AddInternalPolicy(this AuthorizationBuilder builder, string name, params string[] clients)
        => builder.AddPolicy(name, policy => policy
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim("azp", clients));
}
