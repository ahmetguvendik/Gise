using System.Security.Claims;
using Gise.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Gise.Authentication;

// Yöneticinin değiştiren işlemleri son 5 dakikada girilmiş 2FA kodu ister. Keycloak token'a "acr" 2 (kritik işlem için kod
// soruldu) ve "auth_time" (son doğrulama anı) yazar; "acr" token yenilendikçe değişmediği için süreye "auth_time"den bakılır.
// Keycloak'taki akış aynı süreyi kullanır (deploy/scripts/keycloak-2fa.kcadm.sh, loa-max-age=300).
public static class TwoFactor
{
    private const string Level = "2";
    // 300 sn + token doğrulamasındaki saat farkı payı (30 sn).
    private const int MaxAgeSeconds = 330;

    public static bool HasRecentTwoFactor(this ClaimsPrincipal user)
        => user.FindFirst("acr")?.Value == Level
           && long.TryParse(user.FindFirst("auth_time")?.Value, out var authTime)
           && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - authTime <= MaxAgeSeconds;
}

// Yalnızca yöneticinin yapabildiği uçlara eklenir (rol şartı yine policy'de). Başkasının da kullandığı uçlarda denetim
// işleyicide yapılır: komut HasRecentTwoFactor alır ve yönetici yetkisine dayanan durumda bakar.
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireRecentTwoFactorAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.User.HasRecentTwoFactor())
            throw ForbiddenException.TwoFactorRequired();
    }
}
