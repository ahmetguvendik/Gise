using Gise.Identity.Application.Features.Commands.User.Request;
using Gise.Identity.Application.Interfaces;
using MediatR;

namespace Gise.Identity.Application.Features.Handlers.User.CommandHandlers;

public sealed class EnableUserCommandHandler : IRequestHandler<EnableUserCommand>
{
    private readonly IKeycloakUserAdmin _keycloak;

    public EnableUserCommandHandler(IKeycloakUserAdmin keycloak)
    {
        _keycloak = keycloak;
    }

    public Task Handle(EnableUserCommand request, CancellationToken cancellationToken)
        => _keycloak.SetEnabledAsync(request.UserId, enabled: true, cancellationToken);
}
