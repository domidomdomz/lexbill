using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class Attachment : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public Firm? Firm { get; set; }
    public AppUser? UploadedByUser { get; set; }
}
