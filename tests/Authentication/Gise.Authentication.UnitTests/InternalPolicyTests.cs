using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Authentication.UnitTests;

// Sunucu tarafındaki izin listesi: RPC yalnızca adı verilen servis hesaplarına açık; çağıran token'daki "azp"den tanınır.
public sealed class InternalPolicyTests
{
    private static IAuthorizationService Service()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationBuilder().AddInternalPolicy("Okuma", InternalClients.Search, InternalClients.Reservation);
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal Principal(string? azp, bool authenticated = true)
        => new(new ClaimsIdentity(azp is null ? [] : [new Claim("azp", azp)], authenticated ? "test" : null));

    [Theory]
    [InlineData(InternalClients.Search, true)]
    [InlineData(InternalClients.Reservation, true)]
    [InlineData(InternalClients.Order, false)]
    [InlineData("gise-web", false)] // kullanıcı SPA'sının istemcisi
    [InlineData("gise-identity", false)] // başka bir servis hesabı
    public async Task Yalnizca_izin_verilen_istemci_gecer(string client, bool beklenen)
    {
        var result = await Service().AuthorizeAsync(Principal(client), "Okuma");

        Assert.Equal(beklenen, result.Succeeded);
    }

    [Fact]
    public async Task Azp_olmayan_token_gecmez()
        => Assert.False((await Service().AuthorizeAsync(Principal(null), "Okuma")).Succeeded);

    [Fact]
    public async Task Kimliksiz_istek_gecmez()
        => Assert.False((await Service().AuthorizeAsync(Principal(InternalClients.Search, authenticated: false), "Okuma")).Succeeded);
}
