namespace Gise.HealthCheck.Api.Checks;

// Log hattının (uygulama → Kafka → Logstash → Elasticsearch) uçtan uca çalıştığının kanıtı: bu servis düzenli aralıkla kendi
// loguna bir test satırı yazar, LogPipelineHealthCheck o satırın Elasticsearch'e ulaştığını doğrular. Hata oranı kontrolü
// yalnızca Error satırlarını sayar; hat takılırsa hata satırları da ulaşmaz, sayı 0 kalır ve uyarı tam sorun varken susar. Log
// yazıcısı Kafka kapalıyken olayları sessizce düşürür (istekleri yavaşlatmasın diye), yani hat kopukluğu başka türlü görünmez.
// Satır Information seviyesinde: hata oranına karışmaz; Kibana'da log.logger alanıyla ayrılır.
internal sealed class LogPipelineTestLine : BackgroundService
{
    // Elasticsearch'te log.logger alanı: ILogger kategorisi, yani tür adı.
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

    // Servis ne zamandır çalışıyor: yeni başlamış servisin ilk test satırı henüz Elasticsearch'e varmamış olabilir; kontrol buna
    // göre süre tanır.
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
