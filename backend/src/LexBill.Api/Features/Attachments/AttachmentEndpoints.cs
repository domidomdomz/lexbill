using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Attachments;

public static class AttachmentEndpoints
{
    public static IEndpointRouteBuilder MapAttachmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/attachments").WithTags("Attachments");

        group.MapPost("/", UploadAttachmentAsync)
            .WithName("UploadAttachment")
            .RequireAuthorization(AuthPolicies.AnyMember)
            .DisableAntiforgery();

        group.MapGet("/{id:guid}", GetAttachmentAsync)
            .WithName("GetAttachment")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}/download", DownloadAttachmentAsync)
            .WithName("DownloadAttachment")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapDelete("/{id:guid}", DeleteAttachmentAsync)
            .WithName("DeleteAttachment")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    internal static async Task<Result<Attachment>> SaveValidatedFileAsync(
        IFormFile? file,
        AppDbContext db,
        IFileStorage storage,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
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

    private static async Task<IResult> UploadAttachmentAsync(
        IFormFile? file,
        AppDbContext db,
        IFileStorage storage,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var result = await SaveValidatedFileAsync(file, db, storage, tenantContext, clock, audit, ct);
        if (!result.IsSuccess)
        {
            return result.Error!.ToHttpResult();
        }

        var attachment = result.Value!;
        return Results.Created($"/api/attachments/{attachment.Id}", ToDto(attachment));
    }

    private static async Task<IResult> GetAttachmentAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var attachment = await db.Attachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (attachment is null)
        {
            return DomainError.NotFound("attachment.not_found", "Attachment not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(attachment));
    }

    private static async Task<IResult> DownloadAttachmentAsync(
        Guid id,
        AppDbContext db,
        IFileStorage storage,
        CancellationToken ct)
    {
        var attachment = await db.Attachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (attachment is null)
        {
            return DomainError.NotFound("attachment.not_found", "Attachment not found.").ToHttpResult();
        }

        var stream = await storage.OpenReadAsync(attachment.StorageKey, ct);
        if (stream is null)
        {
            return DomainError.NotFound("attachment.file_missing", "Attachment file could not be found in storage.").ToHttpResult();
        }

        return Results.File(stream, attachment.ContentType, attachment.FileName);
    }

    private static async Task<IResult> DeleteAttachmentAsync(
        Guid id,
        AppDbContext db,
        IFileStorage storage,
        ITenantContext tenantContext,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var attachment = await db.Attachments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (attachment is null)
        {
            return DomainError.NotFound("attachment.not_found", "Attachment not found.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        var hasBillingAccess =
            string.Equals(tenantContext.Role, AuthPolicies.FirmAdmin, StringComparison.Ordinal) ||
            string.Equals(tenantContext.Role, AuthPolicies.Billing, StringComparison.Ordinal);

        if (attachment.UploadedByUserId != currentUserId && !hasBillingAccess)
        {
            return DomainError.Forbidden(
                "attachment.forbidden",
                "You can only delete attachments you uploaded.").ToHttpResult();
        }

        var storageKey = attachment.StorageKey;
        db.Attachments.Remove(attachment);
        await db.SaveChangesAsync(ct);

        await storage.DeleteAsync(storageKey, ct);

        await audit.WriteAsync(
            new AuditEvent("attachment.deleted", nameof(Attachment), id),
            ct);

        return Results.NoContent();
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

    internal static AttachmentDto ToDto(Attachment a) => new(
        a.Id,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.UploadedByUserId,
        a.CreatedAt);
}
