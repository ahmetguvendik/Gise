namespace Gise.Identity.Application.Auditing;

// Sayfa yenilemedeki sessiz giriş de LOGIN yazılır: oturumun yalnızca ilk LOGIN'i asıl giriştir.
public static class LoginSessions
{
    // Keycloak yeniden eskiye verir; sonuç da öyle.
    public static IReadOnlyList<KeycloakSecurityEvent> WithoutRepeatedLogins(IReadOnlyList<KeycloakSecurityEvent> newestFirst)
    {
        var seenSessions = new HashSet<string>();
        var kept = new List<KeycloakSecurityEvent>(newestFirst.Count);

        for (var i = newestFirst.Count - 1; i >= 0; i--)
        {
            var securityEvent = newestFirst[i];
            if (IsRepeatedLogin(securityEvent, seenSessions.Add))
                continue;

            kept.Add(securityEvent);
        }

        kept.Reverse();
        return kept;
    }

    // remember: oturum ilk kez görülüyorsa true döner.
    public static bool IsRepeatedLogin(KeycloakSecurityEvent securityEvent, Func<string, bool> remember)
        => securityEvent.Type == SecurityEventTypes.Login
           && securityEvent.SessionId is { Length: > 0 } sessionId
           && !remember(sessionId);
}
