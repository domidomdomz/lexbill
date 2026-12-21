using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;

namespace LexBill.Api.Common.Storage;

public interface IAttachmentUploadService
{
    Task<Result<Attachment>> SaveValidatedFileAsync(IFormFile? file, CancellationToken ct);
}

public sealed class AttachmentUploadService(
    AppDbContext db,
    IFileStorage storage,
    ITenantContext tenantContext,
    IClock clock,
    IAuditWriter audit) : IAttachmentUploadService
{
    public async Task<Result<Attachment>> SaveValidatedFileAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length <= 0)
        {
            return Result<Attachment>.Failure(DomainError.Validation("A non-empty file is required."));
        }

        if (file.Length > FileSignatureValidator.MaxFileSizeBytes)
        {
            return Result<Attachment>.Failure(
                DomainError.Validation($"File exceeds the maximum allowed size of {FileSignatureValidator.MaxFileSizeBytes / (1024 * 1024)} MB."));
        }

        await using var stream = file.OpenReadStream();
        var validationResult = await FileSignatureValidator.ValidateStreamAsync(stream, file.Length, ct);
        if (!validationResult.IsSuccess)
        {
            return Result<Attachment>.Failure(validationResult.Error!);
        }

        var validated = validationResult.Value!;
        var firmId = tenantContext.RequireFirmId();
        var userId = tenantContext.RequireUserId();
        var attachmentId = Guid.NewGuid();
        var safeFileName = SanitizeFileName(file.FileName, validated.Extension);
        var storageKey = $"firms/{firmId:N}/attachments/{attachmentId:N}{validated.Extension}";

        await storage.SaveAsync(storageKey, stream, validated.ContentType, ct);

        var attachment = new Attachment
        {
            Id = attachmentId,
            FirmId = firmId,
            UploadedByUserId = userId,
            FileName = safeFileName,
            ContentType = validated.ContentType,
            SizeBytes = validated.SizeBytes,
            StorageKey = storageKey,
            CreatedAt = clock.UtcNow,
        };

        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "attachment.uploaded",
                nameof(Attachment),
                attachment.Id,
                new { attachment.FileName, attachment.ContentType, attachment.SizeBytes }),
            ct);

        return Result<Attachment>.Success(attachment);
    }

    private static string SanitizeFileName(string? rawFileName, string fallbackExtension)
    {
        var name = Path.GetFileName(rawFileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"upload{fallbackExtension}";
        }

        if (name.Length > 255)
        {
            var ext = Path.GetExtension(name);
            var stem = name[..Math.Max(1, 255 - ext.Length)];
            name = stem + ext;
        }

        return name;
    }
}
