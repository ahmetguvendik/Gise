namespace Gise.Reservation.Application.Features.Queries.SalesQueue.Response;

public sealed class SalesQueueStatusResponse
{
    // Boşsa bu etkinlikte bekleme sırası yoktur.
    public DateTime? SalesStartsAt { get; set; }
    public bool Joined { get; set; }
    // true ise koltuk tutulabilir.
    public bool Admitted { get; set; }
    // Önünüzde içeri alınmayı bekleyen kişi sayısı.
    public long Ahead { get; set; }
    // Satış açılmadıysa açılışa, açıldıysa sıranın gelmesine tahmini saniye.
    public int WaitSeconds { get; set; }
    // Geri sayım tarayıcının saatine güvenmesin.
    public DateTime ServerTime { get; set; }
}
