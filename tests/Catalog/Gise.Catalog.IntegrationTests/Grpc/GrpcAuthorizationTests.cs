using System.Security.Cryptography;
using Gise.Authentication;
using Gise.Catalog.IntegrationTests.Fixtures;
using Gise.Contracts.Grpc.Catalog;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Gise.Catalog.IntegrationTests.Grpc;

// Yetkinin geçildiği, yanıtın yetki hatası olmamasından anlaşılır (ör. NotFound).
public sealed class GrpcAuthorizationTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string Issuer = "http://localhost:8000/auth/realms/gise";
    private static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "test-anahtari" };

    private static string Token(string audience, string? azp, bool expired = false)
    {
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            Claims = azp is null ? null : new Dictionary<string, object> { ["azp"] = azp },
            NotBefore = expired ? now.AddMinutes(-20) : now.AddMinutes(-1),
            Expires = expired ? now.AddMinutes(-10) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256)
        });
    }

    private (CatalogGrpc.CatalogGrpcClient Client, Metadata Headers, WebApplicationFactory<Program> App) Connect(string? token)
    {
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Keycloak:InternalAuthority", "http://keycloak:8080/auth/realms/gise");
            builder.UseSetting("Keycloak:PublicAuthority", Issuer);
            builder.UseSetting("Keycloak:RequireHttpsMetadata", "false");
            builder.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(InternalAuthentication.Scheme, options =>
            {
                // Anahtar buradan (ağ yok); kitle ve issuer ayarları uygulamanınki kalır.
                options.MetadataAddress = string.Empty;
                options.Configuration = new OpenIdConnectConfiguration();
                options.TokenValidationParameters.IssuerSigningKey = SigningKey;
            }));
        });

        // gRPC yalnızca 8081 portundan sunulur (RequireHost): isteğin Host'u o porttan gelmeli.
        var channel = GrpcChannel.ForAddress("http://localhost:8081", new GrpcChannelOptions { HttpClient = app.CreateDefaultClient() });
        var headers = new Metadata();
        if (token is not null)
            headers.Add("Authorization", $"Bearer {token}");
        return (new CatalogGrpc.CatalogGrpcClient(channel), headers, app);
    }

    private static GetEventSummaryRequest Summary() => new() { EventId = Guid.NewGuid().ToString() };

    [Fact]
    public async Task Token_yoksa_Unauthenticated()
    {
        var (client, headers, app) = Connect(null);
        using var _ = app;

        var ex = await Assert.ThrowsAsync<RpcException>(async () => await client.GetEventSummaryAsync(Summary(), headers, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(StatusCode.Unauthenticated, ex.StatusCode);
    }

    [Fact]
    public async Task Kullanici_token_i_gise_api_kitlesiyle_gRPC_de_gecmez()
    {
        var (client, headers, app) = Connect(Token("gise-api", InternalClients.Order));
        using var _ = app;

        var ex = await Assert.ThrowsAsync<RpcException>(async () => await client.GetEventSummaryAsync(Summary(), headers, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(StatusCode.Unauthenticated, ex.StatusCode);
    }

    [Fact]
    public async Task Suresi_dolmus_servis_token_i_gecmez()
    {
        var (client, headers, app) = Connect(Token("gise-internal", InternalClients.Order, expired: true));
        using var _ = app;

        var ex = await Assert.ThrowsAsync<RpcException>(async () => await client.GetEventSummaryAsync(Summary(), headers, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(StatusCode.Unauthenticated, ex.StatusCode);
    }

    [Fact]
    public async Task Baska_servisin_hesabi_o_RPC_ye_yetkili_degilse_PermissionDenied()
    {
        var (client, headers, app) = Connect(Token("gise-internal", InternalClients.Order));
        using var _ = app;

        var ex = await Assert.ThrowsAsync<RpcException>(async () =>
            await client.GetEventSeatsAsync(new GetEventSeatsRequest { EventId = Guid.NewGuid().ToString() }, headers,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(StatusCode.PermissionDenied, ex.StatusCode);
    }

    [Fact]
    public async Task Yetkili_servis_RPC_yi_cagirabilir()
    {
        var (client, headers, app) = Connect(Token("gise-internal", InternalClients.Order));
        using var _ = app;

        var ex = await Assert.ThrowsAsync<RpcException>(async () => await client.GetEventSummaryAsync(Summary(), headers, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Search_yayindaki_etkinlikleri_listeleyebilir()
    {
        var (client, headers, app) = Connect(Token("gise-internal", InternalClients.Search));
        using var _ = app;

        var reply = await client.ListPublishedEventsAsync(new ListPublishedEventsRequest { Page = 0, PageSize = 10 }, headers,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(reply);
    }
}
