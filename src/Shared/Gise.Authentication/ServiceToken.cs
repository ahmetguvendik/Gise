using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gise.Authentication;

// Servisler arası (gRPC) kimlik doğrulama, istemci tarafı. Servisin kendi Keycloak hesabının token'ı (client credentials):
// süresi bitmeden 30 sn önce yenilenir, her çağrıda yeni token istenmez. Identity'deki KeycloakServiceToken ile aynı mantık;
// orada Keycloak yönetim API'si için, burada servisler arası çağrı için.
public sealed class ServiceTokenProvider
{
    // Token ucuna giden istekler bu adlı HttpClient'tan çıkar (süre sınırı, ileride gerekirse ayrı işleyici).
    public const string HttpClientName = "gise-service-token";
    private static readonly TimeSpan RenewBefore = TimeSpan.FromSeconds(30);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _clock;
    private readonly string _tokenUrl;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _renewAt;

    public ServiceTokenProvider(IHttpClientFactory httpClientFactory, TimeProvider clock, string tokenUrl, string clientId, string clientSecret)
    {
        _httpClientFactory = httpClientFactory;
        _clock = clock;
        _tokenUrl = tokenUrl;
        _clientId = clientId;
        _clientSecret = clientSecret;
    }

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        if (_token is { } cached && _clock.GetUtcNow() < _renewAt)
            return cached;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is { } current && _clock.GetUtcNow() < _renewAt)
                return current;

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret
            });

            // Hata HttpRequestException olarak çıkar: gRPC istemcisi bunu "Unavailable" yapar, çağıran servis 503 gibi ele alır.
            // Gizli anahtar iletiye girmez.
            using var response = await _httpClientFactory.CreateClient(HttpClientName).PostAsync(_tokenUrl, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Servis token'ı alınamadı ({_clientId}, HTTP {(int)response.StatusCode}). 401 ise gizli anahtar Keycloak'takiyle aynı değil.", null, response.StatusCode);

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                ?? throw new HttpRequestException($"Servis token'ı alınamadı ({_clientId}): yanıt boş.");
            _token = token.AccessToken;
            _renewAt = _clock.GetUtcNow().AddSeconds(token.ExpiresIn).Subtract(RenewBefore);
            return _token;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Sunucu token'ı reddettiyse (ör. gizli anahtar yenilendi) bir sonraki çağrı yenisini alır.
    public void Invalidate() => _token = null;

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}

// Her giden çağrıya servisin token'ını ekler. Sunucu 401 dönerse token atılır; o çağrı başarısız olur, sonraki çağrı yeni
// token alır (gRPC isteği gövdesi tekrar gönderilemez, bu yüzden aynı çağrı yeniden denenmez).
public sealed class ServiceTokenHandler(ServiceTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(cancellationToken));

        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            tokens.Invalidate();

        return response;
    }
}

public static class ServiceTokenExtensions
{
    // gRPC (ya da herhangi bir HttpClient) istemcisine servisin kendi token'ını ekler:
    //   services.AddGrpcClient<CatalogGrpc.CatalogGrpcClient>(o => ...).AddServiceToken(configuration);
    // Ayarlar Keycloak:ServiceAuth altında: TokenUrl ve ClientId appsettings'te, ClientSecret ortam değişkeniyle
    // (Keycloak__ServiceAuth__ClientSecret) gelir. Eksikse servis açılışta düşer: yanlış ayar ilk çağrıda değil hemen görünür.
    public static IHttpClientBuilder AddServiceToken(this IHttpClientBuilder builder, IConfiguration configuration)
    {
        var auth = configuration.GetSection("Keycloak:ServiceAuth");
        string Required(string key) => auth[key] ?? throw new InvalidOperationException($"Keycloak:ServiceAuth:{key} ayarı eksik.");
        var tokenUrl = Required("TokenUrl");
        var clientId = Required("ClientId");
        var clientSecret = Required("ClientSecret");

        builder.Services.AddHttpClient(ServiceTokenProvider.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        builder.Services.TryAddSingleton(provider => new ServiceTokenProvider(
            provider.GetRequiredService<IHttpClientFactory>(), provider.GetService<TimeProvider>() ?? TimeProvider.System,
            tokenUrl, clientId, clientSecret));
        builder.Services.TryAddTransient<ServiceTokenHandler>();

        return builder.AddHttpMessageHandler<ServiceTokenHandler>();
    }
}
