namespace Gise.Payment.Application.Interfaces;

public interface IChangeAuditCollector
{
    void Add(string change);

    IReadOnlyList<string> Drain();
}
