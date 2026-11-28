using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Gise.Authentication;

// Bütün API'ler token'ı aynı şekilde doğrular. Ayarlar appsettings'teki Keycloak bölümünden okunur; adresler compose'dan
// ortam değişkeniyle gelir.
public static class KeycloakAuthentication
{
    public static AuthorizationBuilder AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => Configure(options, configuration, "Audience"));

        // API kendi policy'lerini dönen builder'a ekler (her API'nin Authentication/Policies.cs dosyası).
        return services.AddAuthorizationBuilder();
    }

    // Kullanıcı şeması (kitle "Audience": gise-api) ile servisler arası şema (kitle "InternalAudience": gise-internal) aynı
    // Keycloak'ı ve aynı kuralları kullanır; yalnızca kitle farklıdır (bkz. InternalAuthentication). defaultAudience verilirse
    // ayar yoksa o kullanılır.
    internal static void Configure(JwtBearerOptions options, IConfiguration configuration, string audienceKey, string? defaultAudience = null)
    {
        var keycloak = configuration.GetSection("Keycloak");
        string Required(string key) => keycloak[key] ?? throw new InvalidOperationException($"Keycloak:{key} ayarı eksik.");
        var audience = defaultAudience is null ? Required(audienceKey) : keycloak[audienceKey] ?? defaultAudience;

        // Anahtarlar konteyner içinden (keycloak:8080) alınır; token'ın issuer'ı ise tarayıcının
        // gördüğü adrestir (localhost:8180). İkisi de geçerli sayılır.
        options.MetadataAddress = $"{Required("InternalAuthority")}/.well-known/openid-configuration";
        options.RequireHttpsMetadata = keycloak.GetValue("RequireHttpsMetadata", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuers = [Required("InternalAuthority"), Required("PublicAuthority")],
            ValidAudience = audience,
            NameClaimType = "preferred_username",
            RoleClaimType = "roles",
            // Keycloak realm anahtarıyla RS256 imzalar; başka algoritma kabul edilmez (derinlemesine savunma:
            // alg karışıklığı kütüphanede zaten engelli).
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            // Varsayılan 5 dk: süresi dolan token 5 dk daha geçerli sayılırdı. Konteynerlerin saati aynı makineden.
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    }
}
