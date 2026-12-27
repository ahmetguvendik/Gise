namespace Gise.Reservation.Application.Interfaces;

public interface IChangeAuditCollector
{
    void Add(string change);

    IReadOnlyList<string> Drain();
}
