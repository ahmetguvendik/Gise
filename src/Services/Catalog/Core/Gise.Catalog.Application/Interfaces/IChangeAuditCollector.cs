namespace Gise.Catalog.Application.Interfaces;

public interface IChangeAuditCollector
{
    void Add(string change);

    IReadOnlyList<string> Drain();
}
