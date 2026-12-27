using Gise.Identity.Application.Users;

namespace Gise.Identity.Application.Interfaces;

// Olay okuyan hesaptan ayrı: audit worker rol yetkisi almaz.
public interface IKeycloakUserAdmin
{
    Task<IReadOnlyList<KeycloakUser>> SearchUsersAsync(string search, int first, int max, CancellationToken cancellationToken = default);

    Task<int> CountUsersAsync(string search, CancellationToken cancellationToken = default);

    Task<KeycloakUser> GetUserAsync(string userId, CancellationToken cancellationToken = default);

    // Doğrudan verilmiş roller; bileşik roller açılmaz.
    Task<IReadOnlyList<string>> GetRealmRolesAsync(string userId, CancellationToken cancellationToken = default);

    Task AddRealmRoleAsync(string userId, string role, CancellationToken cancellationToken = default);

    Task RemoveRealmRoleAsync(string userId, string role, CancellationToken cancellationToken = default);

    Task SetEnabledAsync(string userId, bool enabled, CancellationToken cancellationToken = default);

    // Verilmiş access token'lar süresi bitene kadar (en geç 5 dk) geçerli kalır.
    Task LogOutAsync(string userId, CancellationToken cancellationToken = default);
}
