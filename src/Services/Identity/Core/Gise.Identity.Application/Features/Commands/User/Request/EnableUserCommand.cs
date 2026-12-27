using MediatR;

namespace Gise.Identity.Application.Features.Commands.User.Request;

public sealed class EnableUserCommand : IRequest
{
    public string UserId { get; set; } = string.Empty;

    public string RequestedBy { get; set; } = string.Empty;
}
