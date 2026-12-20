using System.Text.Json;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Pdf;
using LexBill.Api.Common.Storage;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.ClientPortal;

public static class ClientPortalEndpoints
{
    public const string PublicInvoiceRateLimitPolicy = "public-invoice";

    public static IEndpointRouteBuilder MapClientPortalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public/invoices")
            .WithTags("ClientPortal")
            .AllowAnonymous()
            .RequireRateLimiting(PublicInvoiceRateLimitPolicy);

        group.MapGet("/{token}", GetPublicInvoiceAsync)
            .WithName("GetPublicInvoice");

        group.MapGet("/{token}/pdf", DownloadPublicInvoicePdfAsync)
            .WithName("DownloadPublicInvoicePdf");

        group.MapGet("/{token}/logo", DownloadPublicInvoiceLogoAsync)
            .WithName("DownloadPublicInvoiceLogo");

        return app;
    }

    private static async Task<IResult> GetPublicInvoiceAsync(
        string token,
        AppDbContext db,
        HttpResponse response,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var invoice = await db.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.Firm)
            .Include(i => i.Matter)
            .Include(i => i.ClientContact)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .FirstOrDefaultAsync(i => i.PublicToken == token && i.Status != InvoiceStatus.Draft, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var firmSnapshot = DeserializeSnapshot<FirmInvoiceSnapshot>(invoice.FirmSnapshotJson);
        var clientSnapshot = DeserializeSnapshot<ClientInvoiceSnapshot>(invoice.ClientSnapshotJson);

        var logoAttachmentId = firmSnapshot?.LogoAttachmentId ?? invoice.Firm?.LogoAttachmentId;
        var hasLogo = logoAttachmentId.HasValue;
        var encodedToken = Uri.EscapeDataString(token);

        var firmDto = new PublicInvoiceFirmDto(
            Name: firmSnapshot?.Name ?? invoice.Firm?.Name ?? "Law Firm",
            Address: firmSnapshot?.Address ?? invoice.Firm?.Address,
            TaxId: firmSnapshot?.TaxId ?? invoice.Firm?.TaxId,
            AccentColorHex: string.IsNullOrWhiteSpace(firmSnapshot?.AccentColorHex)
                ? (invoice.Firm?.AccentColorHex ?? "#1E3A5F")
                : firmSnapshot.AccentColorHex,
            HasLogo: hasLogo,
            LogoUrl: hasLogo ? $"/api/public/invoices/{encodedToken}/logo" : null);

        var clientDto = new PublicInvoiceClientDto(
            DisplayName: clientSnapshot?.DisplayName ?? invoice.ClientContact?.DisplayName ?? string.Empty,
            Email: clientSnapshot?.Email ?? invoice.ClientContact?.Email,
            Phone: clientSnapshot?.Phone ?? invoice.ClientContact?.Phone,
            Address: clientSnapshot?.Address ?? invoice.ClientContact?.Address);

        var activeAllocated = await db.PaymentAllocations
            .IgnoreQueryFilters()
            .Where(a => a.InvoiceId == invoice.Id && a.FirmId == invoice.FirmId && a.ReversedAt == null)
            .SumAsync(a => (decimal?)a.Amount, ct) ?? 0m;

        var amountPaid = activeAllocated > 0m
            ? activeAllocated
            : (invoice.Status == InvoiceStatus.Paid ? invoice.TotalAmount : 0m);
        var balanceDue = invoice.Status is InvoiceStatus.Paid or InvoiceStatus.Void
            ? 0m
            : Math.Max(0m, invoice.TotalAmount - amountPaid);

        var dto = new PublicInvoiceDto(
            InvoiceNumber: invoice.InvoiceNumber ?? invoice.Id.ToString("N")[..8].ToUpperInvariant(),
            Status: invoice.Status.ToString(),
            IssueDate: invoice.IssueDate,
            DueDate: invoice.DueDate,
            MatterCode: invoice.Matter?.Code,
            MatterTitle: invoice.Matter?.Title,
            CurrencyCode: invoice.CurrencyCode,
            TaxLabel: invoice.TaxLabel,
            TaxPercent: invoice.TaxPercent,
            Subtotal: invoice.Subtotal,
            DiscountAmount: invoice.DiscountAmount,
            TaxableAmount: invoice.TaxableAmount,
            TaxAmount: invoice.TaxAmount,
            TotalAmount: invoice.TotalAmount,
            AmountPaid: amountPaid,
            BalanceDue: balanceDue,
            Notes: invoice.Notes,
            PaymentInstructions: invoice.PaymentInstructions,
            FinalizedAt: invoice.FinalizedAt,
            SentAt: invoice.SentAt,
            VoidedAt: invoice.VoidedAt,
            Firm: firmDto,
            Client: clientDto,
            Lines: invoice.Lines
                .OrderBy(l => l.SortOrder)
                .Select(l => new PublicInvoiceLineDto(
                    l.LineType.ToString(),
                    l.SortOrder,
                    l.EntryDate,
                    l.Description,
                    l.Quantity,
                    l.UnitPrice,
                    l.Amount))
                .ToList(),
            PdfDownloadUrl: $"/api/public/invoices/{encodedToken}/pdf");

        ApplyPublicHeaders(response);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DownloadPublicInvoicePdfAsync(
        string token,
        AppDbContext db,
        IFileStorage fileStorage,
        HttpResponse response,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var invoice = await db.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.PdfAttachment)
            .FirstOrDefaultAsync(i => i.PublicToken == token && i.Status != InvoiceStatus.Draft, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        if (invoice.PdfAttachment is null)
        {
            return DomainError.NotFound("invoice.pdf_not_found", "Invoice PDF has not been generated.").ToHttpResult();
        }

        var stream = await fileStorage.OpenReadAsync(invoice.PdfAttachment.StorageKey, ct);
        if (stream is null)
        {
            return DomainError.NotFound("invoice.pdf_not_found", "Invoice PDF file is missing from storage.").ToHttpResult();
        }

        ApplyPublicHeaders(response);
        return Results.File(stream, "application/pdf", invoice.PdfAttachment.FileName);
    }

    private static async Task<IResult> DownloadPublicInvoiceLogoAsync(
        string token,
        AppDbContext db,
        IFileStorage fileStorage,
        HttpResponse response,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var invoice = await db.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.Firm)
            .FirstOrDefaultAsync(i => i.PublicToken == token && i.Status != InvoiceStatus.Draft, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var firmSnapshot = DeserializeSnapshot<FirmInvoiceSnapshot>(invoice.FirmSnapshotJson);
        var logoAttachmentId = firmSnapshot?.LogoAttachmentId ?? invoice.Firm?.LogoAttachmentId;
        if (logoAttachmentId is null)
        {
            return DomainError.NotFound("firm.logo_not_found", "Firm logo not found.").ToHttpResult();
        }

        var attachment = await db.Attachments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == logoAttachmentId.Value && a.FirmId == invoice.FirmId, ct);

        if (attachment is null)
        {
            return DomainError.NotFound("firm.logo_not_found", "Firm logo not found.").ToHttpResult();
        }

        var stream = await fileStorage.OpenReadAsync(attachment.StorageKey, ct);
        if (stream is null)
        {
            return DomainError.NotFound("firm.logo_not_found", "Firm logo file is missing from storage.").ToHttpResult();
        }

        ApplyPublicHeaders(response);
        return Results.File(stream, attachment.ContentType);
    }

    private static void ApplyPublicHeaders(HttpResponse response)
    {
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        response.Headers.CacheControl = "no-store";
    }

    private static T? DeserializeSnapshot<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
