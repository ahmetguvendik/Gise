using MediatR;

namespace Gise.Identity.Application.Features.Commands.User.Request;

// Verilmiş access token süresi dolana kadar (en geç 5 dk) çalışır.
public sealed class DisableUserCommand : IRequest
{
    public string UserId { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public string RequestedBy { get; set; } = string.Empty;
}
