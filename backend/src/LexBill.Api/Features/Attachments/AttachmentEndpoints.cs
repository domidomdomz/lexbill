using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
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

    private static async Task<IResult> UploadAttachmentAsync(
        IFormFile? file,
        IAttachmentUploadService uploadService,
        CancellationToken ct)
    {
        var result = await uploadService.SaveValidatedFileAsync(file, ct);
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

    internal static AttachmentDto ToDto(Attachment a) => new(
        a.Id,
        a.FileName,
        a.ContentType,
        a.SizeBytes,
        a.UploadedByUserId,
        a.CreatedAt);
}
