using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Invoices;

public static class InvoiceEndpoints
{
    public static IEndpointRouteBuilder MapInvoiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/invoices").WithTags("Invoices");

        group.MapGet("/", ListInvoicesAsync)
            .WithName("ListInvoices")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetInvoiceAsync)
            .WithName("GetInvoice")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateDraftInvoiceAsync)
            .WithName("CreateDraftInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPut("/{id:guid}", UpdateDraftInvoiceAsync)
            .WithName("UpdateDraftInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapDelete("/{id:guid}", DeleteDraftInvoiceAsync)
            .WithName("DeleteDraftInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPost("/{id:guid}/finalize", FinalizeInvoice.HandleAsync)
            .WithName("FinalizeInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPost("/{id:guid}/send", SendInvoice.HandleAsync)
            .WithName("SendInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapPost("/{id:guid}/void", VoidInvoice.HandleAsync)
            .WithName("VoidInvoice")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapGet("/{id:guid}/pdf", DownloadInvoicePdfAsync)
            .WithName("DownloadInvoicePdf")
            .RequireAuthorization(AuthPolicies.AnyMember);

        return app;
    }

    private static async Task<IResult> ListInvoicesAsync(
        AppDbContext db,
        Guid? matterId,
        Guid? clientContactId,
        string? status,
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        IQueryable<Invoice> query = db.Invoices.AsNoTracking();

        if (matterId.HasValue)
        {
            query = query.Where(i => i.MatterId == matterId.Value);
        }

        if (clientContactId.HasValue)
        {
            query = query.Where(i => i.ClientContactId == clientContactId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<InvoiceStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                return DomainError.Validation("Invalid invoice status filter.").ToHttpResult();
            }

            query = query.Where(i => i.Status == parsedStatus);
        }

        if (from.HasValue)
        {
            query = query.Where(i => i.IssueDate >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(i => i.IssueDate <= to.Value);
        }

        var items = await query
            .Include(i => i.Matter)
            .Include(i => i.ClientContact)
            .OrderByDescending(i => i.IssueDate)
            .ThenByDescending(i => i.CreatedAt)
            .ToListAsync(ct);

        return Results.Ok(items.Select(ToListItemDto).ToList());
    }

    private static async Task<IResult> GetInvoiceAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var invoice = await LoadDetailEntityAsync(db, id, ct);
        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        return Results.Ok(ToDetailDto(invoice));
    }

    private static async Task<IResult> CreateDraftInvoiceAsync(
        CreateDraftInvoiceRequest request,
        IValidator<CreateDraftInvoiceRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "Invalid draft invoice payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var userId = tenantContext.RequireUserId();
        var now = clock.UtcNow;

        var firm = await db.Firms.AsNoTracking().FirstOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        var matter = await db.Matters.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.MatterId, ct);
        if (matter is null)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var issueDate = request.IssueDate ?? DateOnly.FromDateTime(now.UtcDateTime);
        var dueDate = request.DueDate ?? issueDate.AddDays(firm.PaymentTermsDays);
        if (dueDate < issueDate)
        {
            return DomainError.Validation("Due date cannot be earlier than issue date.").ToHttpResult();
        }

        var taxPercent = request.TaxPercent ?? firm.TaxPercent;
        var timeEntryIds = (request.TimeEntryIds ?? []).Distinct().ToList();
        var expenseIds = (request.ExpenseIds ?? []).Distinct().ToList();
        var manualLines = request.ManualLines ?? [];

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var timeEntries = timeEntryIds.Count == 0
            ? []
            : await db.TimeEntries
                .AsNoTracking()
                .Where(t => timeEntryIds.Contains(t.Id) && t.MatterId == matter.Id)
                .OrderBy(t => t.EntryDate)
                .ThenBy(t => t.CreatedAt)
                .ToListAsync(ct);

        if (timeEntries.Count != timeEntryIds.Count)
        {
            return DomainError.NotFound(
                "time_entry.not_found",
                "One or more selected time entries were not found on this matter.").ToHttpResult();
        }

        foreach (var te in timeEntries)
        {
            if (!te.IsBillable)
            {
                return DomainError.Unprocessable(
                    "time_entry.not_billable",
                    "Non-billable time entries cannot be added to an invoice.").ToHttpResult();
            }

            if (te.IsRunning)
            {
                return DomainError.Conflict(
                    "time_entry.timer_running",
                    "Stop running timers before adding time entries to an invoice.").ToHttpResult();
            }

            if (te.InvoiceLineId.HasValue)
            {
                return DomainError.Conflict(
                    "time_entry.already_billed",
                    "One or more selected time entries are already linked to an invoice.").ToHttpResult();
            }
        }

        var expenses = expenseIds.Count == 0
            ? []
            : await db.Expenses
                .AsNoTracking()
                .Where(e => expenseIds.Contains(e.Id) && e.MatterId == matter.Id)
                .OrderBy(e => e.ExpenseDate)
                .ThenBy(e => e.CreatedAt)
                .ToListAsync(ct);

        if (expenses.Count != expenseIds.Count)
        {
            return DomainError.NotFound(
                "expense.not_found",
                "One or more selected expenses were not found on this matter.").ToHttpResult();
        }

        foreach (var ex in expenses)
        {
            if (!ex.IsBillable)
            {
                return DomainError.Unprocessable(
                    "expense.not_billable",
                    "Non-billable expenses cannot be added to an invoice.").ToHttpResult();
            }

            if (ex.InvoiceLineId.HasValue)
            {
                return DomainError.Conflict(
                    "expense.already_billed",
                    "One or more selected expenses are already linked to an invoice.").ToHttpResult();
            }
        }

        var invoiceId = Guid.NewGuid();
        var lines = new List<InvoiceLine>();
        var sortOrder = 1;

        foreach (var te in timeEntries)
        {
            lines.Add(new InvoiceLine
            {
                Id = Guid.NewGuid(),
                FirmId = firmId,
                InvoiceId = invoiceId,
                LineType = InvoiceLineType.Time,
                SortOrder = sortOrder++,
                EntryDate = te.EntryDate,
                Description = te.Description,
                Quantity = te.RoundedHours,
                UnitPrice = te.HourlyRate,
                Amount = Money.RoundCurrency(te.Amount),
                SourceTimeEntryId = te.Id,
                CreatedAt = now,
            });
        }

        foreach (var ex in expenses)
        {
            var amount = Money.RoundCurrency(ex.Amount);
            lines.Add(new InvoiceLine
            {
                Id = Guid.NewGuid(),
                FirmId = firmId,
                InvoiceId = invoiceId,
                LineType = InvoiceLineType.Expense,
                SortOrder = sortOrder++,
                EntryDate = ex.ExpenseDate,
                Description = $"{ex.Category}: {ex.Description}",
                Quantity = 1m,
                UnitPrice = ex.Amount,
                Amount = amount,
                SourceExpenseId = ex.Id,
                CreatedAt = now,
            });
        }

        foreach (var ml in manualLines)
        {
            lines.Add(new InvoiceLine
            {
                Id = Guid.NewGuid(),
                FirmId = firmId,
                InvoiceId = invoiceId,
                LineType = InvoiceLineType.Manual,
                SortOrder = sortOrder++,
                EntryDate = ml.EntryDate,
                Description = ml.Description.Trim(),
                Quantity = ml.Quantity,
                UnitPrice = Money.RoundStorage(ml.UnitPrice),
                Amount = InvoiceCalculator.CalculateLineAmount(ml.Quantity, ml.UnitPrice),
                CreatedAt = now,
            });
        }

        var totalsResult = InvoiceCalculator.Calculate(
            lines.Select(l => l.Amount),
            request.DiscountAmount,
            taxPercent);

        if (!totalsResult.IsSuccess)
        {
            return totalsResult.Error!.ToHttpResult();
        }

        var totals = totalsResult.Value!;
        var invoice = new Invoice
        {
            Id = invoiceId,
            FirmId = firmId,
            MatterId = matter.Id,
            ClientContactId = matter.ClientContactId,
            Status = InvoiceStatus.Draft,
            IssueDate = issueDate,
            DueDate = dueDate,
            CurrencyCode = firm.CurrencyCode,
            TaxLabel = firm.TaxLabel,
            TaxPercent = totals.TaxPercent,
            Subtotal = totals.Subtotal,
            DiscountAmount = totals.DiscountAmount,
            TaxableAmount = totals.TaxableAmount,
            TaxAmount = totals.TaxAmount,
            TotalAmount = totals.TotalAmount,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            PaymentInstructions = request.PaymentInstructions is null
                ? firm.PaymentInstructions
                : (string.IsNullOrWhiteSpace(request.PaymentInstructions) ? null : request.PaymentInstructions.Trim()),
            CreatedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
            Lines = lines,
        };

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(ct);

        // Atomically lock each selected time entry and expense to its InvoiceLine inside the same transaction.
        foreach (var line in lines)
        {
            if (line.SourceTimeEntryId is Guid teId)
            {
                var updated = await db.TimeEntries
                    .Where(t => t.Id == teId && t.InvoiceLineId == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.InvoiceLineId, line.Id)
                        .SetProperty(t => t.UpdatedAt, now), ct);

                if (updated != 1)
                {
                    await tx.RollbackAsync(ct);
                    return DomainError.Conflict(
                        "time_entry.already_billed",
                        "A selected time entry was billed concurrently by another request.").ToHttpResult();
                }
            }

            if (line.SourceExpenseId is Guid exId)
            {
                var updated = await db.Expenses
                    .Where(e => e.Id == exId && e.InvoiceLineId == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(e => e.InvoiceLineId, line.Id)
                        .SetProperty(e => e.UpdatedAt, now), ct);

                if (updated != 1)
                {
                    await tx.RollbackAsync(ct);
                    return DomainError.Conflict(
                        "expense.already_billed",
                        "A selected expense was billed concurrently by another request.").ToHttpResult();
                }
            }
        }

        await tx.CommitAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.draft_created",
                nameof(Invoice),
                invoice.Id,
                new
                {
                    invoice.MatterId,
                    invoice.ClientContactId,
                    LineCount = lines.Count,
                    invoice.TotalAmount,
                }),
            ct);

        var loaded = await LoadDetailEntityAsync(db, invoice.Id, ct);
        return Results.Created($"/api/invoices/{invoice.Id}", ToDetailDto(loaded!));
    }

    private static async Task<IResult> UpdateDraftInvoiceAsync(
        Guid id,
        UpdateDraftInvoiceRequest request,
        IValidator<UpdateDraftInvoiceRequest> validator,
        AppDbContext db,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation(
                "Invalid draft invoice payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var invoice = await db.Invoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return DomainError.Conflict(
                "invoice.not_draft",
                "Only draft invoices can be edited.").ToHttpResult();
        }

        var taxPercent = request.TaxPercent ?? invoice.TaxPercent;
        var totalsResult = InvoiceCalculator.Calculate(
            invoice.Lines.Select(l => l.Amount),
            request.DiscountAmount,
            taxPercent);

        if (!totalsResult.IsSuccess)
        {
            return totalsResult.Error!.ToHttpResult();
        }

        if (request.ExpectedVersion.HasValue)
        {
            db.Entry(invoice).Property(x => x.Version).OriginalValue = request.ExpectedVersion.Value;
        }

        var totals = totalsResult.Value!;
        invoice.IssueDate = request.IssueDate;
        invoice.DueDate = request.DueDate;
        invoice.TaxPercent = totals.TaxPercent;
        invoice.Subtotal = totals.Subtotal;
        invoice.DiscountAmount = totals.DiscountAmount;
        invoice.TaxableAmount = totals.TaxableAmount;
        invoice.TaxAmount = totals.TaxAmount;
        invoice.TotalAmount = totals.TotalAmount;
        invoice.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        invoice.PaymentInstructions = string.IsNullOrWhiteSpace(request.PaymentInstructions)
            ? null
            : request.PaymentInstructions.Trim();
        invoice.UpdatedAt = clock.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return DomainError.Conflict(
                "invoice.concurrency_conflict",
                "The invoice was modified by another request. Please refresh and try again.").ToHttpResult();
        }

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.draft_updated",
                nameof(Invoice),
                invoice.Id,
                new { invoice.DiscountAmount, invoice.TaxPercent, invoice.TotalAmount, invoice.DueDate }),
            ct);

        var loaded = await LoadDetailEntityAsync(db, invoice.Id, ct);
        return Results.Ok(ToDetailDto(loaded!));
    }

    private static async Task<IResult> DeleteDraftInvoiceAsync(
        Guid id,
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

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return DomainError.Conflict(
                "invoice.not_draft",
                "Only draft invoices can be deleted. Use void for finalized invoices.").ToHttpResult();
        }

        var now = clock.UtcNow;
        var lineIds = invoice.Lines.Select(l => l.Id).ToList();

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

        db.Invoices.Remove(invoice);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.draft_deleted",
                nameof(Invoice),
                id,
                new { ReleasedLineCount = lineIds.Count }),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> DownloadInvoicePdfAsync(
        Guid id,
        AppDbContext db,
        IFileStorage fileStorage,
        CancellationToken ct)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .Include(i => i.PdfAttachment)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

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

        return Results.File(stream, "application/pdf", invoice.PdfAttachment.FileName);
    }

    internal static Task<Invoice?> LoadDetailEntityAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        db.Invoices
            .AsNoTracking()
            .Include(i => i.Matter)
            .Include(i => i.ClientContact)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .FirstOrDefaultAsync(i => i.Id == id, ct);

    private static InvoiceListItemDto ToListItemDto(Invoice i) => new(
        i.Id,
        i.InvoiceNumber,
        i.Status.ToString(),
        i.MatterId,
        i.Matter?.Code,
        i.Matter?.Title,
        i.ClientContactId,
        i.ClientContact?.DisplayName,
        i.IssueDate,
        i.DueDate,
        i.CurrencyCode,
        i.Subtotal,
        i.DiscountAmount,
        i.TaxAmount,
        i.TotalAmount,
        i.Version,
        i.CreatedAt,
        i.UpdatedAt);

    internal static InvoiceDetailDto ToDetailDto(Invoice i) => new(
        i.Id,
        i.InvoiceNumber,
        i.Status.ToString(),
        i.MatterId,
        i.Matter?.Code,
        i.Matter?.Title,
        i.ClientContactId,
        i.ClientContact?.DisplayName,
        i.ClientContact?.Email,
        i.IssueDate,
        i.DueDate,
        i.CurrencyCode,
        i.TaxLabel,
        i.TaxPercent,
        i.Subtotal,
        i.DiscountAmount,
        i.TaxableAmount,
        i.TaxAmount,
        i.TotalAmount,
        i.Notes,
        i.PaymentInstructions,
        i.PublicToken,
        i.PdfAttachmentId,
        i.FinalizedAt,
        i.SentAt,
        i.VoidedAt,
        i.VoidReason,
        i.Version,
        i.Lines.OrderBy(l => l.SortOrder).Select(l => new InvoiceLineDto(
            l.Id,
            l.LineType.ToString(),
            l.SortOrder,
            l.EntryDate,
            l.Description,
            l.Quantity,
            l.UnitPrice,
            l.Amount,
            l.SourceTimeEntryId,
            l.SourceExpenseId)).ToList(),
        i.CreatedAt,
        i.UpdatedAt);
}
