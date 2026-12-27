namespace Gise.Catalog.Application.Caching;

// "catalog:" öneki, aynı Redis'teki koltuk kilitleriyle karışmasın diye.
public static class CacheKeys
{
    public static string Event(Guid id) => $"catalog:event:{id}";

    public static string EventSummary(Guid id) => $"catalog:event-summary:{id}";

    public static string Venue(Guid id) => $"catalog:venue:{id}";

    public const string Venues = "catalog:venues";

    public static string[] ForEvent(Guid id) => [Event(id), EventSummary(id)];

    public static string[] ForVenue(Guid id) => [Venue(id), Venues];
}
