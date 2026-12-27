using Gise.Identity.Application.Interfaces;

namespace Gise.Identity.Application.Auditing;

// Bellekte: tek worker varsayar; yeniden başlayınca aradaki olaylar denetime girmez.
public sealed class InMemoryKeycloakEventCursor : IKeycloakEventCursor
{
    private KeycloakEventPosition? _position;

    public ValueTask<KeycloakEventPosition?> ReadAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(_position);

    public ValueTask WriteAsync(KeycloakEventPosition position, CancellationToken cancellationToken = default)
    {
        _position = position;
        return ValueTask.CompletedTask;
    }
}
