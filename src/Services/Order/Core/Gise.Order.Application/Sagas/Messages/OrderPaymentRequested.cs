namespace Gise.Order.Application.Sagas.Messages;

// Kartın tam numarası order-api'de kalır; saga'ya son dört hanesi gelir.
public sealed class OrderPaymentRequested
{
    public Guid OrderId { get; set; }

    // Payment'ta idempotency anahtarı.
    public Guid PaymentId { get; set; }
    public string CardLast4 { get; set; } = string.Empty;
}
