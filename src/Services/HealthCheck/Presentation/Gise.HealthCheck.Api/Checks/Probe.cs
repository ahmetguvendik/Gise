using System.Globalization;

namespace Gise.HealthCheck.Api.Checks;

internal static class Probe
{
    public const string HttpClientName = "probe";

    // Konteynerde kültür verisi olmayabilir: binlik ayracı elle verilir.
    private static readonly NumberFormatInfo TurkishNumbers = new() { NumberGroupSeparator = "." };

    // Slack bu açıklamayı 300 karakterde kırpar.
    private const int MaxListedProblems = 3;

    public static string Display(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? $"{uri.Host}:{uri.Port}{uri.AbsolutePath}" : url;

    public static string Reason(Exception ex)
        => ex is TaskCanceledException ? "zaman aşımı" : ex.InnerException?.Message ?? ex.Message;

    public static string Number(long value) => value.ToString("N0", TurkishNumbers);

    public static string Problems(IReadOnlyList<string> problems)
        => string.Join("; ", problems.Take(MaxListedProblems)) + (problems.Count > MaxListedProblems ? $" (+{problems.Count - MaxListedProblems} sorun daha)" : string.Empty);

    public static string Duration(TimeSpan span)
        => span.TotalSeconds >= 60 && span.TotalSeconds % 60 == 0 ? $"{span.TotalMinutes:0} dakika" : $"{span.TotalSeconds:0} sn";
}
