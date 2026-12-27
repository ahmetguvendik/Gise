namespace Gise.Catalog.Application.Features.Commands.Media.Response;

public sealed class CommitUploadResponse
{
    public string Key { get; set; } = string.Empty;
    public string? Url { get; set; }
}
