namespace Gise.Ticket.Application.Interfaces;

public interface ITicketStorage
{
    Task UploadPdfAsync(string key, byte[] content, CancellationToken cancellationToken);

    // Silinemezse hata fırlatmaz: çağıran iş bozulmasın.
    Task TryDeletePdfAsync(string key, CancellationToken cancellationToken);

    TicketDownload CreateDownloadUrl(string key, string fileName);
}

public sealed record TicketDownload(string Url, int ExpiresInSeconds);
