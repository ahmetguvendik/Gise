namespace Gise.Identity.Application.Auditing;

public sealed class KeycloakSecurityEvent
{
    public string Id { get; init; } = string.Empty;

    public long Time { get; init; }

    public string Type { get; init; } = string.Empty;

    // Var olmayan hesapla denemede boş.
    public string? UserId { get; init; }

    public string? SessionId { get; init; }

    public string? IpAddress { get; init; }

    public string? ClientId { get; init; }

    public string? Error { get; init; }

    public string? CredentialType { get; init; }
}
