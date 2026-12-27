namespace Gise.Catalog.Application;

// Dakikaya yuvarlanır: form saniye taşımaz, yoksa saat değişmiş sayılır.
internal static class SalesStartTime
{
    public static DateTime? ToMinuteUtc(this DateTimeOffset? value)
        => value is { } time
            ? new DateTime(time.UtcTicks - time.UtcTicks % TimeSpan.TicksPerMinute, DateTimeKind.Utc)
            : null;
}
