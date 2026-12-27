namespace Gise.Catalog.Application.Features.Commands.Media.Response;

public sealed class CreateUploadUrlResponse
{
    public string UploadUrl { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
}
