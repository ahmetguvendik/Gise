using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

// Log hattı test satırı (bkz. LogPipelineTestLine): son MaxAge içinde en az bir test satırı Elasticsearch'e ulaştı mı. Ulaşmadıysa
// uygulama → Kafka → Logstash → Elasticsearch yolunda bir yerde kopukluk var ve hata oranı uyarısı bu sırada kör: hata satırları
// da ulaşmıyor. Servis yeni başlamışsa ilk test satırının varması için süre tanınır. Elasticsearch'e sorulamıyorsa "sorun yok"
// denmez: hata oranı kontrolüyle aynı ilke.
internal sealed class LogPipelineHealthCheck : IHealthCheck
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly LogPipelineTestLine _testLine;
    private readonly string _countUrl;
    private readonly TimeSpan _maxAge;
    private readonly AuthenticationHeaderValue? _authorization;

    public LogPipelineHealthCheck(
        IHttpClientFactory httpClientFactory, LogPipelineTestLine testLine, string baseUrl, string indexPattern, TimeSpan maxAge, string? username, string? password)
    {
        _httpClientFactory = httpClientFactory;
        _testLine = testLine;
        _countUrl = $"{baseUrl.TrimEnd('/')}/{indexPattern}/_count";
        _maxAge = maxAge;
        if (!string.IsNullOrEmpty(username))
            _authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new
            {
                query = new
                {
                    @bool = new
                    {
                        filter = new object[]
                        {
                            new { term = new Dictionary<string, string> { ["log.logger"] = LogPipelineTestLine.LoggerName } },
                            new { range = new Dictionary<string, object> { ["@timestamp"] = new { gte = $"now-{(int)_maxAge.TotalSeconds}s" } } }
                        }
                    }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, _countUrl) { Content = JsonContent.Create(query), Headers = { Authorization = _authorization } };
            using var response = await _httpClientFactory.CreateClient(Probe.HttpClientName).SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
                return new HealthCheckResult(context.Registration.FailureStatus, $"Log hattı test satırı sorgulanamadı: Elasticsearch HTTP {(int)response.StatusCode} döndü.");

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var count = document.RootElement.GetProperty("count").GetInt32();

            if (count > 0)
                return HealthCheckResult.Healthy($"Son {Probe.Duration(_maxAge)} içinde {count} test satırı Elasticsearch'e ulaştı.");

            if (_testLine.RunningFor < _maxAge)
                return HealthCheckResult.Healthy($"Servis {(int)_testLine.RunningFor.TotalSeconds} sn önce başladı, ilk test satırı bekleniyor.");

            return new HealthCheckResult(context.Registration.FailureStatus,
                $"Son {Probe.Duration(_maxAge)} içinde hiç test satırı Elasticsearch'e ulaşmadı: log hattı (uygulama → Kafka → Logstash → Elasticsearch) takılı; hata oranı uyarısı bu sırada kör.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, $"Log hattı test satırı sorgulanamadı: {Probe.Reason(ex)}.");
        }
    }
}
