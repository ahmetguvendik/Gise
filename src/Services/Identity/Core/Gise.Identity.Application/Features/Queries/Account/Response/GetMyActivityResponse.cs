namespace Gise.Identity.Application.Features.Queries.Account.Response;

public sealed class GetMyActivityResponse
{
    // UTC.
    public DateTime Time { get; set; }

    public string Type { get; set; } = string.Empty;

    public bool Failed { get; set; }

    public string? Error { get; set; }

    public string? CredentialType { get; set; }

    public string? IpAddress { get; set; }
}
