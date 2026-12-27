namespace Gise.Reservation.Application.Features.Queries.SalesQueue.Response;

public sealed class SalesQueueStatusResponse
{
    // Boşsa bekleme sırası yok.
    public DateTime? SalesStartsAt { get; set; }
    public bool Joined { get; set; }
    public bool Admitted { get; set; }
    public long Ahead { get; set; }
    public int WaitSeconds { get; set; }
    // Geri sayım tarayıcının saatine güvenmesin.
    public DateTime ServerTime { get; set; }
}
