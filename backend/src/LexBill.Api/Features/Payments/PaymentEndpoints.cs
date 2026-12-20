using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Payments;

public static class PaymentEndpoints
{
    private static readonly InvoiceStatus[] OpenStatuses =
    [
        InvoiceStatus.Finalized,
        InvoiceStatus.Sent,
        InvoiceStatus.PartiallyPaid,
    ];

    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payments")
            .WithTags("Payments")
            .RequireAuthorization(AuthPolicies.BillingAccess);

        group.MapGet("/", ListPaymentsAsync);
        group.MapGet("/open-invoices", ListOpenInvoicesAsync);
        group.MapGet("/{id:guid}", GetPaymentAsync);
        group.MapPost("/", CreatePaymentAsync);
        group.MapPost("/{id:guid}/allocations", AllocatePaymentAsync);
        group.MapPost("/{id:guid}/allocations/{allocationId:guid}/reverse", ReverseAllocationAsync);

        return app;
    }

    private static async Task<IResult> ListPaymentsAsync(
        Guid? clientContactId,
        AppDbContext db,
        CancellationToken ct)
    {
        var query = db.Payments
            .AsNoTracking()
            .Include(p => p.ClientContact)
            .Include(p => p.Allocations)
                .ThenInclude(a => a.Invoice)
            .AsQueryable();

        if (clientContactId.HasValue)
        {
            query = query.Where(p => p.ClientContactId == clientContactId.Value);
        }

        var payments = await query
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.CreatedAt)
            .ToListAsync(ct);

        return Results.Ok(payments.Select(ToDto).ToList());
    }

    private static async Task<IResult> ListOpenInvoicesAsync(
        Guid? clientContactId,
        AppDbContext db,
        CancellationToken ct)
    {
        var query = db.Invoices
            .AsNoTracking()
            .Include(i => i.Matter)
            .Where(i => OpenStatuses.Contains(i.Status));

        if (clientContactId.HasValue)
        {
            query = query.Where(i => i.ClientContactId == clientContactId.Value);
        }

        var invoices = await query
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.IssueDate)
            .ToListAsync(ct);

        if (invoices.Count == 0)
        {
            return Results.Ok(Array.Empty<OpenInvoiceForPaymentDto>());
        }

        var invoiceIds = invoices.Select(i => i.Id).ToList();
        var allocatedByInvoice = await db.PaymentAllocations
            .AsNoTracking()
            .Where(a => invoiceIds.Contains(a.InvoiceId) && a.ReversedAt == null)
            .GroupBy(a => a.InvoiceId)
            .Select(g => new { InvoiceId = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.InvoiceId, x => x.Total, ct);

        var dtos = invoices
            .Select(inv =>
            {
                var allocated = Money.RoundCurrency(allocatedByInvoice.GetValueOrDefault(inv.Id, 0m));
                var remaining = Money.RoundCurrency(Math.Max(0m, inv.TotalAmount - allocated));
                return new OpenInvoiceForPaymentDto(
                    inv.Id,
                    inv.InvoiceNumber,
                    inv.Status.ToString(),
                    inv.MatterId,
                    inv.Matter?.Code,
                    inv.Matter?.Title,
                    inv.IssueDate,
                    inv.DueDate,
                    inv.CurrencyCode,
                    inv.TotalAmount,
                    allocated,
                    remaining);
            })
            .Where(d => d.RemainingBalance > 0m)
            .ToList();

        return Results.Ok(dtos);
    }

    private static async Task<IResult> GetPaymentAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var payment = await LoadPaymentAsync(db, id, ct);
        if (payment is null)
        {
            return DomainError.NotFound("payment.not_found", "Payment not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(payment));
    }

    private static async Task<IResult> CreatePaymentAsync(
        CreatePaymentRequest request,
        IValidator<CreatePaymentRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation("Invalid payment payload.", new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var userId = tenantContext.RequireUserId();

        var contactExists = await db.Contacts
            .AsNoTracking()
            .AnyAsync(c => c.Id == request.ClientContactId, ct);
        if (!contactExists)
        {
            return DomainError.NotFound("contact.not_found", "Client contact not found.").ToHttpResult();
        }

        var firm = await db.Firms
            .AsNoTracking()
            .FirstAsync(f => f.Id == firmId, ct);

        var method = Enum.Parse<PaymentMethod>(request.Method, ignoreCase: true);
        var amount = Money.RoundCurrency(request.Amount);
        var now = clock.UtcNow;

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            ClientContactId = request.ClientContactId,
            PaymentDate = request.PaymentDate,
            Amount = amount,
            CurrencyCode = firm.CurrencyCode,
            Method = method,
            Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            RecordedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Payments.Add(payment);

        if (request.Allocations is { Count: > 0 })
        {
            var allocationError = await ApplyAllocationsAsync(
                db,
                payment,
                paymentRemainingUnallocated: amount,
                request.Allocations,
                userId,
                now,
                ct);

            if (allocationError is not null)
            {
                await tx.RollbackAsync(ct);
                return allocationError.ToHttpResult();
            }
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return DomainError.Conflict(
                "payment.concurrency_conflict",
                "Payment or invoice was modified concurrently. Please refresh and try again.").ToHttpResult();
        }

        await audit.WriteAsync(
            new AuditEvent(
                "payment.recorded",
                nameof(Payment),
                payment.Id,
                new
                {
                    payment.ClientContactId,
                    payment.Amount,
                    Method = payment.Method.ToString(),
                    AllocationCount = request.Allocations?.Count ?? 0,
                }),
            ct);

        var loaded = await LoadPaymentAsync(db, payment.Id, ct);
        return Results.Created($"/api/payments/{payment.Id}", ToDto(loaded!));
    }

    private static async Task<IResult> AllocatePaymentAsync(
        Guid id,
        AllocatePaymentRequest request,
        IValidator<AllocatePaymentRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation("Invalid payment payload.", new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var userId = tenantContext.RequireUserId();

        var payment = await db.Payments
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (payment is null)
        {
            return DomainError.NotFound("payment.not_found", "Payment not found.").ToHttpResult();
        }

        if (request.ExpectedVersion.HasValue && payment.Version != request.ExpectedVersion.Value)
        {
            return DomainError.Conflict(
                "payment.concurrency_conflict",
                "Payment was modified by another request. Please refresh and try again.").ToHttpResult();
        }

        var alreadyAllocated = payment.Allocations
            .Where(a => a.ReversedAt is null)
            .Sum(a => a.Amount);
        var paymentRemaining = Money.RoundCurrency(payment.Amount - alreadyAllocated);
        var now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var allocationError = await ApplyAllocationsAsync(
            db,
            payment,
            paymentRemaining,
            request.Allocations,
            userId,
            now,
            ct);

        if (allocationError is not null)
        {
            await tx.RollbackAsync(ct);
            return allocationError.ToHttpResult();
        }

        payment.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return DomainError.Conflict(
                "payment.concurrency_conflict",
                "Payment or invoice was modified concurrently. Please refresh and try again.").ToHttpResult();
        }

        await audit.WriteAsync(
            new AuditEvent(
                "payment.allocated",
                nameof(Payment),
                payment.Id,
                new
                {
                    AllocationCount = request.Allocations.Count,
                    TotalAllocated = request.Allocations.Sum(a => Money.RoundCurrency(a.Amount)),
                }),
            ct);

        var loaded = await LoadPaymentAsync(db, payment.Id, ct);
        return Results.Ok(ToDto(loaded!));
    }

    private static async Task<IResult> ReverseAllocationAsync(
        Guid id,
        Guid allocationId,
        ReverseAllocationRequest? request,
        IValidator<ReverseAllocationRequest> validator,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var req = request ?? new ReverseAllocationRequest();
        var validation = await validator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return DomainError.Validation("Invalid reversal payload.", new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var userId = tenantContext.RequireUserId();

        var payment = await db.Payments
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (payment is null)
        {
            return DomainError.NotFound("payment.not_found", "Payment not found.").ToHttpResult();
        }

        if (req.ExpectedPaymentVersion.HasValue && payment.Version != req.ExpectedPaymentVersion.Value)
        {
            return DomainError.Conflict(
                "payment.concurrency_conflict",
                "Payment was modified by another request. Please refresh and try again.").ToHttpResult();
        }

        var allocation = payment.Allocations.FirstOrDefault(a => a.Id == allocationId);
        if (allocation is null)
        {
            return DomainError.NotFound("payment.allocation_not_found", "Payment allocation not found.").ToHttpResult();
        }

        if (allocation.ReversedAt.HasValue)
        {
            return DomainError.Conflict(
                "payment.allocation_already_reversed",
                "This payment allocation has already been reversed.").ToHttpResult();
        }

        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == allocation.InvoiceId, ct);
        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        var now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        allocation.ReversedAt = now;
        allocation.ReversedByUserId = userId;
        allocation.ReversalReason = string.IsNullOrWhiteSpace(req.Reason) ? null : req.Reason.Trim();

        var remainingInvoiceAllocated = await db.PaymentAllocations
            .Where(a => a.InvoiceId == invoice.Id && a.ReversedAt == null && a.Id != allocation.Id)
            .SumAsync(a => (decimal?)a.Amount, ct) ?? 0m;

        invoice.Status = InvoiceStatusCalculator.RecalculateForPayments(
            invoice.Status,
            invoice.TotalAmount,
            remainingInvoiceAllocated,
            wasSent: invoice.SentAt.HasValue);
        invoice.UpdatedAt = now;
        payment.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            return DomainError.Conflict(
                "payment.concurrency_conflict",
                "Payment or invoice was modified concurrently. Please refresh and try again.").ToHttpResult();
        }

        await audit.WriteAsync(
            new AuditEvent(
                "payment.allocation_reversed",
                nameof(PaymentAllocation),
                allocation.Id,
                new
                {
                    PaymentId = payment.Id,
                    InvoiceId = invoice.Id,
                    allocation.Amount,
                    allocation.ReversalReason,
                    NewInvoiceStatus = invoice.Status.ToString(),
                }),
            ct);

        var loaded = await LoadPaymentAsync(db, payment.Id, ct);
        return Results.Ok(ToDto(loaded!));
    }

    private static async Task<DomainError?> ApplyAllocationsAsync(
        AppDbContext db,
        Payment payment,
        decimal paymentRemainingUnallocated,
        IReadOnlyList<PaymentAllocationItemRequest> requestedAllocations,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var invoiceIds = requestedAllocations.Select(a => a.InvoiceId).Distinct().ToList();
        var invoices = await db.Invoices
            .Where(i => invoiceIds.Contains(i.Id))
            .ToListAsync(ct);

        // Ensure every invoice belongs to this client contact (cross-tenant invoices are already filtered out and will be NotFound).
        foreach (var invoice in invoices)
        {
            if (invoice.ClientContactId != payment.ClientContactId)
            {
                return DomainError.Validation(
                    $"Invoice '{invoice.InvoiceNumber ?? invoice.Id.ToString()}' does not belong to this payment's client.");
            }
        }

        var activeAllocatedByInvoice = await db.PaymentAllocations
            .Where(a => invoiceIds.Contains(a.InvoiceId) && a.ReversedAt == null)
            .GroupBy(a => a.InvoiceId)
            .Select(g => new { InvoiceId = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.InvoiceId, x => x.Total, ct);

        var openBalances = invoices
            .Select(inv =>
            {
                var alreadyAllocated = activeAllocatedByInvoice.GetValueOrDefault(inv.Id, 0m);
                var remaining = Money.RoundCurrency(Math.Max(0m, inv.TotalAmount - alreadyAllocated));
                var isOpen = OpenStatuses.Contains(inv.Status);
                return new OpenInvoiceBalance(inv.Id, remaining, isOpen);
            })
            .ToList();

        var domainRequests = requestedAllocations
            .Select(a => new AllocationRequest(a.InvoiceId, a.Amount))
            .ToList();

        var planResult = PaymentAllocator.ValidateAndPlan(paymentRemainingUnallocated, openBalances, domainRequests);
        if (!planResult.IsSuccess)
        {
            return planResult.Error!;
        }

        var invoiceById = invoices.ToDictionary(i => i.Id);
        foreach (var item in planResult.Value!.Allocations)
        {
            var invoice = invoiceById[item.InvoiceId];
            var allocation = new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                FirmId = payment.FirmId,
                PaymentId = payment.Id,
                InvoiceId = invoice.Id,
                Amount = item.Amount,
                AllocatedAt = now,
                AllocatedByUserId = userId,
            };

            db.PaymentAllocations.Add(allocation);

            var newTotalAllocated = Money.RoundCurrency(
                activeAllocatedByInvoice.GetValueOrDefault(invoice.Id, 0m) + item.Amount);
            activeAllocatedByInvoice[invoice.Id] = newTotalAllocated;

            invoice.Status = InvoiceStatusCalculator.RecalculateForPayments(
                invoice.Status,
                invoice.TotalAmount,
                newTotalAllocated,
                wasSent: invoice.SentAt.HasValue);
            invoice.UpdatedAt = now;
        }

        return null;
    }

    private static Task<Payment?> LoadPaymentAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        db.Payments
            .AsNoTracking()
            .Include(p => p.ClientContact)
            .Include(p => p.Allocations)
                .ThenInclude(a => a.Invoice)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    private static PaymentDto ToDto(Payment payment)
    {
        var allocatedAmount = Money.RoundCurrency(
            payment.Allocations.Where(a => a.ReversedAt is null).Sum(a => a.Amount));
        var unallocatedAmount = Money.RoundCurrency(Math.Max(0m, payment.Amount - allocatedAmount));

        var allocationDtos = payment.Allocations
            .OrderByDescending(a => a.AllocatedAt)
            .Select(a => new PaymentAllocationDto(
                a.Id,
                a.PaymentId,
                a.InvoiceId,
                a.Invoice?.InvoiceNumber,
                a.Invoice?.Status.ToString() ?? string.Empty,
                a.Amount,
                a.AllocatedAt,
                a.ReversedAt,
                a.ReversalReason))
            .ToList();

        return new PaymentDto(
            payment.Id,
            payment.ClientContactId,
            payment.ClientContact?.DisplayName,
            payment.PaymentDate,
            payment.Amount,
            allocatedAmount,
            unallocatedAmount,
            payment.CurrencyCode,
            payment.Method.ToString(),
            payment.Reference,
            payment.Notes,
            payment.Version,
            allocationDtos,
            payment.CreatedAt,
            payment.UpdatedAt);
    }
}
