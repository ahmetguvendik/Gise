namespace Gise.Reservation.Application.Interfaces;

public interface ISalesQueue
{
    // Satış açılmadan gelenler kurayla, sonrakiler geliş sırasıyla dizilir.
    Task<long> JoinAsync(Guid eventId, string customerId, DateTime salesStartsAt, DateTime now, DateTime keepUntil);

    Task<long?> GetRankAsync(Guid eventId, string customerId);
}
