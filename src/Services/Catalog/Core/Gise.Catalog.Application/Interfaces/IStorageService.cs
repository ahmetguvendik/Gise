namespace Gise.Catalog.Application.Interfaces;

public interface IStorageService
{
    long MaxUploadSizeBytes { get; }

    PresignedUpload CreateUploadUrl(string contentType);

    Task<string> CommitAsync(string stagingKey, CancellationToken cancellationToken);

    string? ResolvePublicUrl(string? key);

    string? ResolveSrcset(string? key);
}

public record PresignedUpload(string UploadUrl, string Key, string ContentType, int ExpiresInSeconds);
