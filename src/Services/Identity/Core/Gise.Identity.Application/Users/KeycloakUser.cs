namespace Gise.Identity.Application.Users;

public sealed record KeycloakUser(
    string Id,
    string Email,
    string? FirstName,
    string? LastName,
    bool Enabled,
    bool EmailVerified);
