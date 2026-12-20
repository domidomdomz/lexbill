using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Invoices;

public sealed record VoidInvoiceRequest(string? Reason = null);

public static class VoidInvoice
{
    public static async Task<IResult> HandleAsync(
        Guid id,
        VoidInvoiceRequest? request,
        AppDbContext db,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var invoice = await db.Invoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var activeAllocatedAmount = await db.PaymentAllocations
            .Where(a => a.InvoiceId == invoice.Id && a.ReversedAt == null)
            .SumAsync(a => (decimal?)a.Amount, ct) ?? 0m;

        if (activeAllocatedAmount <= 0m && invoice.Status is InvoiceStatus.Paid or InvoiceStatus.PartiallyPaid)
        {
            activeAllocatedAmount = invoice.TotalAmount > 0m ? invoice.TotalAmount : 1m;
        }

        var canVoid = InvoiceStatusCalculator.CanVoid(invoice.Status, activeAllocatedAmount);
        if (!canVoid.IsSuccess)
        {
            return canVoid.Error!.ToHttpResult();
        }

        var now = clock.UtcNow;
        var lineIds = invoice.Lines.Select(l => l.Id).ToList();
        var reason = string.IsNullOrWhiteSpace(request?.Reason) ? null : request.Reason.Trim();
        if (reason is { Length: > 500 })
        {
            return DomainError.Validation("Void reason cannot exceed 500 characters.").ToHttpResult();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (lineIds.Count > 0)
        {
            await db.TimeEntries
                .Where(t => t.InvoiceLineId != null && lineIds.Contains(t.InvoiceLineId.Value))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.InvoiceLineId, (Guid?)null)
                    .SetProperty(t => t.UpdatedAt, now), ct);

            await db.Expenses
                .Where(e => e.InvoiceLineId != null && lineIds.Contains(e.InvoiceLineId.Value))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.InvoiceLineId, (Guid?)null)
                    .SetProperty(e => e.UpdatedAt, now), ct);
        }

        invoice.Status = InvoiceStatus.Void;
        invoice.VoidedAt = now;
        invoice.VoidReason = reason;
        invoice.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.voided",
                nameof(Invoice),
                invoice.Id,
                new
                {
                    invoice.InvoiceNumber,
                    invoice.VoidReason,
                    ReleasedLineCount = lineIds.Count,
                }),
            ct);

        var loaded = await InvoiceEndpoints.LoadDetailEntityAsync(db, invoice.Id, ct);
        return Results.Ok(InvoiceEndpoints.ToDetailDto(loaded!));
    }
}
