using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Gise.Authentication;

public static class KeycloakAuthentication
{
    public static AuthorizationBuilder AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => Configure(options, configuration, "Audience"));

        return services.AddAuthorizationBuilder();
    }

    internal static void Configure(JwtBearerOptions options, IConfiguration configuration, string audienceKey, string? defaultAudience = null)
    {
        var keycloak = configuration.GetSection("Keycloak");
        string Required(string key) => keycloak[key] ?? throw new InvalidOperationException($"Keycloak:{key} ayarı eksik.");
        var audience = defaultAudience is null ? Required(audienceKey) : keycloak[audienceKey] ?? defaultAudience;

        // Anahtarlar konteyner içinden alınır; issuer tarayıcının gördüğü adrestir, ikisi de kabul edilir.
        options.MetadataAddress = $"{Required("InternalAuthority")}/.well-known/openid-configuration";
        options.RequireHttpsMetadata = keycloak.GetValue("RequireHttpsMetadata", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuers = [Required("InternalAuthority"), Required("PublicAuthority")],
            ValidAudience = audience,
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            // Başka algoritma kabul edilmez (derinlemesine savunma).
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            // Varsayılan 5 dk olsa süresi dolan token 5 dk daha geçerli sayılırdı.
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    }
}
