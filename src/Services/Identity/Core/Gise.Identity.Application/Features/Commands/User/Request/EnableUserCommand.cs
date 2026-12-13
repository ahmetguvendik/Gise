using MediatR;

namespace Gise.Identity.Application.Features.Commands.User.Request;

// Admin: devre dışı bırakılmış hesabı yeniden açar. Kullanıcı bir sonraki girişinde her şeyi olduğu gibi bulur.
public sealed class EnableUserCommand : IRequest
{
    public string UserId { get; set; } = string.Empty;

    // İşlemi yapan admin (token'daki sub).
    public string RequestedBy { get; set; } = string.Empty;
}
