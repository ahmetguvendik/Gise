namespace Gise.Catalog.Application;

// Satış başlangıcı dakika hassasiyetindedir: formdaki saat alanı saniye taşımaz, kaydedilen değer aynen geri gelmelidir
// (yoksa satışı açılmış etkinliğin adını düzelten admin, saati de değiştirmiş sayılır).
internal static class SalesStartTime
{
    public static DateTime? ToMinuteUtc(this DateTimeOffset? value)
        => value is { } time
            ? new DateTime(time.UtcTicks - time.UtcTicks % TimeSpan.TicksPerMinute, DateTimeKind.Utc)
            : null;
}
