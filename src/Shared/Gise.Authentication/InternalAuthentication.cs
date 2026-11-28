using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Authentication;

// Servisler arası (gRPC) kimlik doğrulama, sunucu tarafı. Çağıran servis kendi Keycloak servis hesabıyla (client credentials,
// bkz. ServiceTokenExtensions) token alır. Sunucu bu token'ı kullanıcı token'ıyla aynı Keycloak'tan ama AYRI bir şemayla ve
// AYRI bir kitleyle ("gise-internal") doğrular: kullanıcı token'ı (gise-api) gRPC'yi, servis token'ı da REST uçlarını çağıramaz.
public static class InternalAuthentication
{
    public const string Scheme = "Internal";
    public const string DefaultAudience = "gise-internal";

    // Ayarlar kullanıcı şemasıyla aynı Keycloak bölümünden; kitle isteğe bağlı Keycloak:InternalAudience.
    public static IServiceCollection AddInternalAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication()
            .AddJwtBearer(Scheme, options => KeycloakAuthentication.Configure(options, configuration, "InternalAudience", DefaultAudience));
        return services;
    }

    // Yalnızca verilen servis hesaplarına açık policy: istemci adı token'daki "azp" claim'inden okunur. gRPC yöntemine
    // [Authorize(Policy = ...)] ile bağlanır; şema policy'nin içinde olduğu için ayrıca belirtmek gerekmez.
    public static AuthorizationBuilder AddInternalPolicy(this AuthorizationBuilder builder, string name, params string[] clients)
        => builder.AddPolicy(name, policy => policy
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim("azp", clients));
}
