namespace Gise.Contracts.Commands;

// Cevap beklenmez; sonradan gelen ödeme isteği para çekmez.
public sealed class RefundPayment
{
    public Guid OrderId { get; set; }
}
