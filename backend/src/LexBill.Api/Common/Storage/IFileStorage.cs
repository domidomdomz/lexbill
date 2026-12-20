namespace LexBill.Api.Common.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// "Local" (default for development) or "S3" (Cloudflare R2 / AWS S3 / S3-compatible).
    /// </summary>
    public string Provider { get; set; } = "Local";

    public string LocalRootPath { get; set; } = "App_Data/uploads";

    public string? S3Bucket { get; set; }
    public string? S3Endpoint { get; set; }
    public string S3Region { get; set; } = "auto";
    public string? S3AccessKeyId { get; set; }
    public string? S3SecretAccessKey { get; set; }
    public bool S3ForcePathStyle { get; set; } = true;
}

public interface IFileStorage
{
    Task SaveAsync(string storageKey, Stream content, string contentType, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default);
    Task DeleteAsync(string storageKey, CancellationToken ct = default);
}
