namespace Gise.HealthCheck.Api.Checks;

// Log hattı koparsa hata sayısı 0 kalır; bu satır kopukluğu görünür kılar (Information: hata sayılmaz).
internal sealed class LogPipelineTestLine : BackgroundService
{
    // Elasticsearch'teki log.logger alanı tür adıdır.
    public static readonly string LoggerName = typeof(LogPipelineTestLine).FullName!;

    private readonly ILogger<LogPipelineTestLine> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _clock;
    private readonly DateTimeOffset _startedAt;

    public LogPipelineTestLine(ILogger<LogPipelineTestLine> logger, TimeSpan interval, TimeProvider clock)
    {
        _logger = logger;
        _interval = interval;
        _clock = clock;
        _startedAt = clock.GetUtcNow();
    }

    public TimeSpan RunningFor => _clock.GetUtcNow() - _startedAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval, _clock);

        try
        {
            do
            {
                _logger.LogInformation("Log hattı test satırı: uygulama, Kafka, Logstash ve Elasticsearch yolu çalışıyor.");
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Kapanış: beklenen çıkış.
        }
    }
}
