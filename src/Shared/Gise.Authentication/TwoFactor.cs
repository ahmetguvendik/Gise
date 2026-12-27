using System.Security.Claims;
using Gise.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Gise.Authentication;

// "acr" token yenilenince değişmez: süreye "auth_time"den bakılır (Keycloak'ta loa-max-age=300).
public static class TwoFactor
{
    private const string Level = "2";
    // 300 sn ve saat farkı payı (30 sn).
    private const int MaxAgeSeconds = 330;

    public static bool HasRecentTwoFactor(this ClaimsPrincipal user)
        => user.FindFirst("acr")?.Value == Level
           && long.TryParse(user.FindFirst("auth_time")?.Value, out var authTime)
           && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - authTime <= MaxAgeSeconds;
}

// Yalnızca yöneticiye özel uçlar için; ortak uçlarda işleyici HasRecentTwoFactor'a bakar.
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireRecentTwoFactorAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.User.HasRecentTwoFactor())
            throw ForbiddenException.TwoFactorRequired();
    }
}
