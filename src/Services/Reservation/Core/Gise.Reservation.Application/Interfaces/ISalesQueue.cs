namespace Gise.Reservation.Application.Interfaces;

// Satış saati olan etkinliğin bekleme sırası (bkz. tasarım 5.2). Müşterinin yeri sıraya girerken bir kez belirlenir.
public interface ISalesQueue
{
    // Sırada değilse ekler: satış açılmadan gelenin yeri kurayla, açıldıktan sonra gelenin yeri geliş sırasıyla belirlenir.
    // 0'dan başlayan sırasını döner.
    Task<long> JoinAsync(Guid eventId, string customerId, DateTime salesStartsAt, DateTime now, DateTime keepUntil);

    // 0'dan başlayan sıra; sırada değilse null.
    Task<long?> GetRankAsync(Guid eventId, string customerId);
}
