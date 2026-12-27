using Microsoft.AspNetCore.Http;
using Serilog.Core;
using Serilog.Events;

namespace Gise.Logging;

// Yalnızca sub ve roller: ad ve e-posta kişisel veri, loga girmez.
public sealed class UserEnricher : ILogEventEnricher
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserEnricher(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null)
            return;

        // Kimlik kontrolünden önce: adres en çok anonim isteklerde lazım.
        var clientIp = ResolveClientIp(context);
        if (!string.IsNullOrEmpty(clientIp))
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("client.ip", clientIp));

        if (context.User.Identity?.IsAuthenticated != true)
            return;

        var subject = context.User.FindFirst("sub")?.Value;
        if (!string.IsNullOrEmpty(subject))
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("actor.id", subject));

        // Keycloak'ın herkese verdiği varsayılan roller bir şey anlatmaz.
        var roles = context.User.FindAll("roles")
            .Select(claim => claim.Value)
            .Where(role => !IsKeycloakDefaultRole(role))
            .ToArray();
        if (roles.Length > 0)
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("actor.roles", roles));
    }

    private static bool IsKeycloakDefaultRole(string role) =>
        role.StartsWith("default-roles-", StringComparison.Ordinal) || role is "offline_access" or "uma_authorization";

    // X-Forwarded-For uydurulabilir: yalnızca loglama için, yetki kararında kullanılmaz.
    private static string? ResolveClientIp(HttpContext context)
    {
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
            return forwardedFor.Split(',')[0].Trim();

        var realIp = context.Request.Headers["X-Real-IP"].ToString();
        if (!string.IsNullOrWhiteSpace(realIp))
            return realIp.Trim();

        return context.Connection.RemoteIpAddress?.ToString();
    }
}
