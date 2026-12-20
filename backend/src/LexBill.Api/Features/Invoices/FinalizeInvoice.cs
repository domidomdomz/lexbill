using System.Security.Cryptography;
using System.Text.Json;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Pdf;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Invoices;

public static class FinalizeInvoice
{
    public static async Task<IResult> HandleAsync(
        Guid id,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IFileStorage fileStorage,
        IInvoicePdfGenerator pdfGenerator,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var userId = tenantContext.RequireUserId();
        var now = clock.UtcNow;

        var invoice = await db.Invoices
            .Include(i => i.Matter)
            .Include(i => i.ClientContact)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return DomainError.Conflict(
                "invoice.not_draft",
                "Only draft invoices can be finalized.").ToHttpResult();
        }

        if (invoice.Lines.Count == 0)
        {
            return DomainError.Unprocessable(
                "invoice.no_lines",
                "Cannot finalize an invoice with no line items.").ToHttpResult();
        }

        var firm = await db.Firms.AsNoTracking().FirstOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        byte[]? firmLogoBytes = null;
        if (firm.LogoAttachmentId is Guid logoId)
        {
            var logoAttachment = await db.Attachments.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == logoId, ct);
            if (logoAttachment is not null)
            {
                await using var logoStream = await fileStorage.OpenReadAsync(logoAttachment.StorageKey, ct);
                if (logoStream is not null)
                {
                    using var ms = new MemoryStream();
                    await logoStream.CopyToAsync(ms, ct);
                    firmLogoBytes = ms.ToArray();
                }
            }
        }

        var firmSnapshot = new FirmInvoiceSnapshot(
            firm.Name,
            firm.Address,
            firm.TaxId,
            firm.AccentColorHex,
            invoice.CurrencyCode,
            invoice.TaxLabel,
            firm.LogoAttachmentId);

        var clientSnapshot = new ClientInvoiceSnapshot(
            invoice.ClientContact?.DisplayName ?? string.Empty,
            invoice.ClientContact?.Email,
            invoice.ClientContact?.Phone,
            invoice.ClientContact?.Address);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var counterId = Guid.NewGuid();
        var year = invoice.IssueDate.Year;
        var sequences = await db.Database
            .SqlQuery<int>($"""
                INSERT INTO invoice_counters ("Id", "FirmId", "Year", "LastSequence", "UpdatedAt")
                VALUES ({counterId}, {firmId}, {year}, 1, {now})
                ON CONFLICT ("FirmId", "Year")
                DO UPDATE SET "LastSequence" = invoice_counters."LastSequence" + 1, "UpdatedAt" = EXCLUDED."UpdatedAt"
                RETURNING "LastSequence" AS "Value"
                """)
            .ToListAsync(ct);
        var nextSequence = sequences[0];

        var invoiceNumber = InvoiceNumbering.Format(firm.InvoicePrefix, year, nextSequence);
        var publicToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var pdfModel = new InvoicePdfModel(
            InvoiceNumber: invoiceNumber,
            Status: InvoiceStatus.Finalized.ToString(),
            IssueDate: invoice.IssueDate,
            DueDate: invoice.DueDate,
            MatterCode: invoice.Matter?.Code,
            MatterTitle: invoice.Matter?.Title,
            Firm: firmSnapshot,
            Client: clientSnapshot,
            FirmLogoBytes: firmLogoBytes,
            Subtotal: invoice.Subtotal,
            DiscountAmount: invoice.DiscountAmount,
            TaxableAmount: invoice.TaxableAmount,
            TaxPercent: invoice.TaxPercent,
            TaxAmount: invoice.TaxAmount,
            TotalAmount: invoice.TotalAmount,
            Notes: invoice.Notes,
            PaymentInstructions: invoice.PaymentInstructions,
            Lines: invoice.Lines
                .OrderBy(l => l.SortOrder)
                .Select(l => new InvoicePdfLineItem(
                    l.EntryDate,
                    l.LineType.ToString(),
                    l.Description,
                    l.Quantity,
                    l.UnitPrice,
                    l.Amount))
                .ToList());

        var pdfBytes = pdfGenerator.Generate(pdfModel);
        var pdfAttachmentId = Guid.NewGuid();
        var safeFileName = $"{invoiceNumber}.pdf";
        var storageKey = $"{firmId}/invoices/{invoice.Id}/{pdfAttachmentId:N}.pdf";

        await using (var pdfStream = new MemoryStream(pdfBytes))
        {
            await fileStorage.SaveAsync(storageKey, pdfStream, "application/pdf", ct);
        }

        var pdfAttachment = new Attachment
        {
            Id = pdfAttachmentId,
            FirmId = firmId,
            UploadedByUserId = userId,
            FileName = safeFileName,
            ContentType = "application/pdf",
            SizeBytes = pdfBytes.LongLength,
            StorageKey = storageKey,
            CreatedAt = now,
        };

        db.Attachments.Add(pdfAttachment);

        invoice.InvoiceNumber = invoiceNumber;
        invoice.PublicToken = publicToken;
        invoice.FirmSnapshotJson = JsonSerializer.Serialize(firmSnapshot);
        invoice.ClientSnapshotJson = JsonSerializer.Serialize(clientSnapshot);
        invoice.PdfAttachmentId = pdfAttachmentId;
        invoice.Status = InvoiceStatus.Finalized;
        invoice.FinalizedAt = now;
        invoice.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.finalized",
                nameof(Invoice),
                invoice.Id,
                new
                {
                    invoice.InvoiceNumber,
                    invoice.TotalAmount,
                    invoice.PdfAttachmentId,
                }),
            ct);

        var loaded = await InvoiceEndpoints.LoadDetailEntityAsync(db, invoice.Id, ct);
        return Results.Ok(InvoiceEndpoints.ToDetailDto(loaded!));
    }
}
