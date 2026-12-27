using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Identity.Api.Authentication;

public static class Policies
{
    public const string Admin = nameof(Admin);

    public static AuthorizationBuilder AddIdentityPolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(Admin, policy => policy.RequireRole(Roles.Admin));
}
