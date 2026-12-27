namespace Gise.Order.Domain.Enums;

// Saga'nın ara adımları burada değil, saga durumunda.
public enum OrderStatus
{
    Pending,
    AwaitingPayment,

    PaymentProcessing,
    Completed,
    Cancelled,
    Expired,

    // Yalnızca iptal edilen etkinliğin tamamlanmış siparişleri.
    Refunded
}
