using System.Diagnostics;

namespace Gise.Logging;

// Kafka kendiliğinden izlenmez: outbox ve inbox span'i mesajın traceparent'ına bağlanır.
public static class AppTracing
{
    public const string SourceName = "Gise";

    public static readonly ActivitySource Source = new(SourceName);

    public static Activity StartLinked(string name, string? traceParent, ActivityKind kind = ActivityKind.Internal)
    {
        var activity = Source.StartActivity(name, kind, parentId: traceParent!);
        if (activity is not null)
            return activity;

        // Dinleyici yoksa (APM kapalı) da trace.id kaybolmasın diye düz Activity.
        var fallback = new Activity(name);
        if (!string.IsNullOrEmpty(traceParent))
            fallback.SetParentId(traceParent);

        return fallback.Start();
    }
}
