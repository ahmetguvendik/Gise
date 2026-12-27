using Gise.Exceptions;
using Gise.Identity.Application.Features.Commands.User.Request;
using Gise.Identity.Application.Interfaces;
using MediatR;

namespace Gise.Identity.Application.Features.Handlers.User.CommandHandlers;

public sealed class DisableUserCommandHandler : IRequestHandler<DisableUserCommand>
{
    private readonly IKeycloakUserAdmin _keycloak;

    public DisableUserCommandHandler(IKeycloakUserAdmin keycloak)
    {
        _keycloak = keycloak;
    }

    public async Task Handle(DisableUserCommand request, CancellationToken cancellationToken)
    {
        // Kendini kapatan admin sistemi adminsiz bırakabilir.
        if (request.UserId == request.RequestedBy)
            throw BusinessException.CannotDisableSelf();

        await _keycloak.SetEnabledAsync(request.UserId, enabled: false, cancellationToken);

        await _keycloak.LogOutAsync(request.UserId, cancellationToken);
    }
}
