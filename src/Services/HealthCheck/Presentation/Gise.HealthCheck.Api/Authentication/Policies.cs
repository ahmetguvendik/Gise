using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.HealthCheck.Api.Authentication;

public static class Policies
{
    public const string Admin = nameof(Admin);

    // Yalnızca admin: adlar, hata metinleri ve adresler saldırgana keşif verir.
    public static AuthorizationBuilder AddHealthCheckPolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(Admin, policy => policy.RequireRole(Roles.Admin));
}
