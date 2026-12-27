using Gise.Identity.Application.Auditing;

namespace Gise.Identity.Application.Interfaces;

public interface IKeycloakEventCursor
{
    ValueTask<KeycloakEventPosition?> ReadAsync(CancellationToken cancellationToken = default);

    ValueTask WriteAsync(KeycloakEventPosition position, CancellationToken cancellationToken = default);
}
