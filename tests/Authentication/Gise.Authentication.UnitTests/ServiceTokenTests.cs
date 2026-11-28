using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Authentication.UnitTests;

// Servisler arası token'ın istemci tarafı: önbellek, yenileme, hata ve her çağrıya Bearer eklenmesi. Keycloak ve karşı servis
// sahte HTTP işleyicileridir; ağ ve saat yoktur.
public sealed class ServiceTokenTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private const string Secret = "gizli-anahtar-123";

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    // Keycloak'ın token ucu: her istekte sıradaki token'ı ("token-1", "token-2"…) döner, gelen gövdeyi kaydeder.
    private sealed class TokenEndpoint : HttpMessageHandler
    {
        private int _calls;
        public int Calls => _calls;
        public List<string> Bodies { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int ExpiresIn { get; set; } = 300;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var n = Interlocked.Increment(ref _calls);
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            lock (Bodies) Bodies.Add(body);
            // Eşzamanlı çağrıların aynı ana denk gelmesi için kısa bekleme.
            await Task.Delay(20, cancellationToken);
            return Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status) { Content = new StringContent($$"""{"access_token":"token-{{n}}","expires_in":{{ExpiresIn}}}""", Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(Status);
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    // Karşı servis (gRPC sunucusu): gelen Authorization başlığını kaydeder, istenen durumu döner.
    private sealed class Downstream : HttpMessageHandler
    {
        public List<AuthenticationHeaderValue?> Seen { get; } = [];
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add(request.Headers.Authorization);
            return Task.FromResult(new HttpResponseMessage(Status));
        }
    }

    private static ServiceTokenProvider Provider(TokenEndpoint endpoint, FakeTime clock)
        => new(new Factory(endpoint), clock, "http://keycloak/token", InternalClients.Order, Secret);

    [Fact]
    public async Task Ikinci_cagri_onbellekten_gelir_ve_istek_dogru_gider()
    {
        var endpoint = new TokenEndpoint();
        var provider = Provider(endpoint, new FakeTime(T0));

        var first = await provider.GetAsync(CancellationToken.None);
        var second = await provider.GetAsync(CancellationToken.None);

        Assert.Equal("token-1", first);
        Assert.Equal(first, second);
        Assert.Equal(1, endpoint.Calls);
        var body = Assert.Single(endpoint.Bodies);
        Assert.Contains("grant_type=client_credentials", body);
        Assert.Contains("client_id=gise-svc-order", body);
        Assert.Contains($"client_secret={Secret}", body);
    }

    [Fact]
    public async Task Sure_bitmeden_30_sn_once_yenilenir()
    {
        var endpoint = new TokenEndpoint { ExpiresIn = 300 };
        var clock = new FakeTime(T0);
        var provider = Provider(endpoint, clock);

        Assert.Equal("token-1", await provider.GetAsync(CancellationToken.None));

        clock.Now = T0.AddSeconds(269);
        Assert.Equal("token-1", await provider.GetAsync(CancellationToken.None));
        Assert.Equal(1, endpoint.Calls);

        clock.Now = T0.AddSeconds(271);
        Assert.Equal("token-2", await provider.GetAsync(CancellationToken.None));
        Assert.Equal(2, endpoint.Calls);
    }

    [Fact]
    public async Task Invalidate_sonraki_cagrida_yeni_token_aldirir()
    {
        var endpoint = new TokenEndpoint();
        var provider = Provider(endpoint, new FakeTime(T0));

        Assert.Equal("token-1", await provider.GetAsync(CancellationToken.None));
        provider.Invalidate();

        Assert.Equal("token-2", await provider.GetAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Esozamanli_cagrilar_tek_istege_birlesir()
    {
        var endpoint = new TokenEndpoint();
        var provider = Provider(endpoint, new FakeTime(T0));

        var tokens = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => provider.GetAsync(CancellationToken.None)));

        Assert.Equal(1, endpoint.Calls);
        Assert.All(tokens, token => Assert.Equal("token-1", token));
    }

    [Fact]
    public async Task Keycloak_hata_verirse_HttpRequestException_atar_ve_gizli_anahtar_iletiye_girmez()
    {
        var endpoint = new TokenEndpoint { Status = HttpStatusCode.Unauthorized };
        var provider = Provider(endpoint, new FakeTime(T0));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => provider.GetAsync(CancellationToken.None));

        Assert.Contains("gise-svc-order", ex.Message);
        Assert.Contains("401", ex.Message);
        Assert.DoesNotContain(Secret, ex.Message);
    }

    [Fact]
    public async Task Handler_her_cagriya_Bearer_basligi_ekler()
    {
        var downstream = new Downstream();
        var handler = new ServiceTokenHandler(Provider(new TokenEndpoint(), new FakeTime(T0))) { InnerHandler = downstream };
        using var invoker = new HttpMessageInvoker(handler);

        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "http://catalog-api:8081/catalog.CatalogGrpc/GetEventSummary"), CancellationToken.None);

        var header = Assert.Single(downstream.Seen)!;
        Assert.Equal("Bearer", header.Scheme);
        Assert.Equal("token-1", header.Parameter);
    }

    [Fact]
    public async Task Sunucu_401_donerse_token_atilir_ve_sonraki_cagri_yenisini_alir()
    {
        var endpoint = new TokenEndpoint();
        var downstream = new Downstream { Status = HttpStatusCode.Unauthorized };
        var handler = new ServiceTokenHandler(Provider(endpoint, new FakeTime(T0))) { InnerHandler = downstream };
        using var invoker = new HttpMessageInvoker(handler);

        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "http://catalog-api:8081/x"), CancellationToken.None);
        downstream.Status = HttpStatusCode.OK;
        await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "http://catalog-api:8081/x"), CancellationToken.None);

        Assert.Equal(2, endpoint.Calls);
        Assert.Equal(["token-1", "token-2"], downstream.Seen.Select(h => h!.Parameter));
    }

    [Fact]
    public async Task Token_alinamazsa_cagri_gonderilmez_ve_HttpRequestException_ile_duser()
    {
        var endpoint = new TokenEndpoint { Status = HttpStatusCode.InternalServerError };
        var downstream = new Downstream();
        var handler = new ServiceTokenHandler(Provider(endpoint, new FakeTime(T0))) { InnerHandler = downstream };
        using var invoker = new HttpMessageInvoker(handler);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "http://catalog-api:8081/x"), CancellationToken.None));

        Assert.Empty(downstream.Seen);
    }

    private static IConfiguration Settings(params (string Key, string Value)[] values)
        => new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => $"Keycloak:ServiceAuth:{v.Key}", v => (string?)v.Value)).Build();

    [Fact]
    public void Eksik_ayarda_kayit_aninda_duser()
    {
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddHttpClient("hedef")
            .AddServiceToken(Settings(("TokenUrl", "http://keycloak/token"), ("ClientId", InternalClients.Order))));

        Assert.Contains("ClientSecret", ex.Message);
    }

    [Fact]
    public async Task Ayarlar_tamamsa_istemci_hatti_token_ekler()
    {
        var endpoint = new TokenEndpoint();
        var downstream = new Downstream();
        var services = new ServiceCollection();
        services.AddHttpClient(ServiceTokenProvider.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => endpoint);
        services.AddHttpClient("hedef")
            .AddServiceToken(Settings(("TokenUrl", "http://keycloak/token"), ("ClientId", InternalClients.Search), ("ClientSecret", Secret)))
            .ConfigurePrimaryHttpMessageHandler(() => downstream);
        await using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("hedef");
        await client.PostAsync("http://reservation-api:8081/x", new StringContent(""), TestContext.Current.CancellationToken);
        await client.PostAsync("http://reservation-api:8081/x", new StringContent(""), TestContext.Current.CancellationToken);

        Assert.Equal(1, endpoint.Calls);
        Assert.Contains("client_id=gise-svc-search", Assert.Single(endpoint.Bodies));
        Assert.All(downstream.Seen, h => Assert.Equal("token-1", h!.Parameter));
        Assert.Equal(2, downstream.Seen.Count);
    }
}
