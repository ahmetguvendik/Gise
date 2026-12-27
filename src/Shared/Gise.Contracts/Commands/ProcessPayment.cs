namespace Gise.Contracts.Commands;

public sealed class ProcessPayment
{
    // Idempotency anahtarı: para bir kez çekilir.
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }

    // Kartın tam numarası mesajlarda taşınmaz.
    public string CardLast4 { get; set; } = string.Empty;
}
