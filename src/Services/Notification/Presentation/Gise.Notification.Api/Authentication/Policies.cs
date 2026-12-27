using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Notification.Api.Authentication;

public static class Policies
{
    public const string Admin = nameof(Admin);

    public static AuthorizationBuilder AddNotificationPolicies(this AuthorizationBuilder builder) => builder
        .AddPolicy(Admin, policy => policy.RequireRole(Roles.Admin));
}
