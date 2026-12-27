using MediatR;

namespace Gise.Identity.Application.Features.Commands.User.Request;

public sealed class RevokeRoleCommand : IRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;

    public string RequestedBy { get; set; } = string.Empty;
}
