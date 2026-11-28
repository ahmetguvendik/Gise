namespace Gise.Catalog.Application.Caching;

// Önbellek grupları: her grubun süresi appsettings'te Cache:TtlMinutes:<grup> ile verilir (dakika; tanımsızsa
// Cache:TtlMinutes:Default). Mekân listesi ve mekân detayı aynı grupta: ikisi de aynı komutlarla silinir.
public static class CacheGroups
{
    public const string Event = "Event";

    public const string EventSummary = "EventSummary";

    public const string Venue = "Venue";
}
