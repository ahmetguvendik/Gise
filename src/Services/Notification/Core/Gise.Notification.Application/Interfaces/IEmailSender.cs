namespace Gise.Notification.Application.Interfaces;

public interface IEmailSender
{
    // Geçici hata exception fırlatır; mesaj yeniden denenir.
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken);
}
