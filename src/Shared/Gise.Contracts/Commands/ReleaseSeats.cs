namespace Gise.Contracts.Commands;

// Cevap beklenmez; tutma yoksa ya da bırakılmışsa zararsızdır.
public sealed class ReleaseSeats
{
    public Guid OrderId { get; set; }

    // Tutma henüz yoksa "bırakıldı" kaydı bu bilgilerle yazılır.
    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
}
