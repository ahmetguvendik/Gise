using MediatR;

namespace Gise.Identity.Application.Features.Commands.User.Request;

// Admin: hesabı devre dışı bırakır. Kullanıcı giriş yapamaz ve açık oturumları kapanır; hiçbir veri silinmez, EnableUserCommand
// geri açar. Verilmiş access token'ı süresi dolana kadar (en geç 5 dk) çalışır. Sebep zorunlu (10-100 karakter, kural
// DisableUserCommandValidator'da) ve denetim satırına yazılır: kim, kimi, neden kapattı.
public sealed class DisableUserCommand : IRequest
{
    public string UserId { get; set; } = string.Empty;

    // Admin'in yazdığı sebep; baştaki ve sondaki boşluklar atılmış hâliyle doğrulanır.
    public string Reason { get; set; } = string.Empty;

    // İşlemi yapan admin (token'daki sub).
    public string RequestedBy { get; set; } = string.Empty;
}
