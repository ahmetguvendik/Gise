using Gise.Exceptions;
using Gise.Identity.Application.Features.Commands.User.Request;
using Gise.Identity.Application.Interfaces;
using Gise.Identity.Application.Users;
using MediatR;

namespace Gise.Identity.Application.Features.Handlers.User.CommandHandlers;

public sealed class GrantRoleCommandHandler : IRequestHandler<GrantRoleCommand>
{
    private readonly IKeycloakUserAdmin _keycloak;

    public GrantRoleCommandHandler(IKeycloakUserAdmin keycloak)
    {
        _keycloak = keycloak;
    }

    public async Task Handle(GrantRoleCommand request, CancellationToken cancellationToken)
    {
        // Doğrulanmamış e-posta başkasının olabilir.
        var user = await _keycloak.GetUserAsync(request.UserId, cancellationToken);
        if (!user.EmailVerified)
            throw BusinessException.UserEmailNotVerified(request.UserId);

        await _keycloak.AddRealmRoleAsync(request.UserId, request.Role, cancellationToken);

        // Açık oturum 2FA'sız açılmış olabilir: kapatılır, yeni yönetici bir sonraki girişte 2FA kurar.
        if (request.Role == AssignableRoles.Admin)
            await _keycloak.LogOutAsync(request.UserId, cancellationToken);
    }
}
