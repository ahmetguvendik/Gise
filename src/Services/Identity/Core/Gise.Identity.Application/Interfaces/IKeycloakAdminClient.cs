using Gise.Identity.Application.Auditing;

namespace Gise.Identity.Application.Interfaces;

// gise-identity hesabının tek yetkisi olayları okumak (view-events).
public interface IKeycloakAdminClient
{
    Task<IReadOnlyList<KeycloakSecurityEvent>> GetSecurityEventsAsync(
        IReadOnlyCollection<string> types,
        string? userId,
        int first,
        int max,
        CancellationToken cancellationToken = default);
}
