using FluentValidation;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Features.Attachments;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Expenses;

public static class ExpenseEndpoints
{
    public static IEndpointRouteBuilder MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/expenses").WithTags("Expenses");

        group.MapGet("/", ListExpensesAsync)
            .WithName("ListExpenses")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapGet("/{id:guid}", GetExpenseAsync)
            .WithName("GetExpense")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/", CreateExpenseAsync)
            .WithName("CreateExpense")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPut("/{id:guid}", UpdateExpenseAsync)
            .WithName("UpdateExpense")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapDelete("/{id:guid}", DeleteExpenseAsync)
            .WithName("DeleteExpense")
            .RequireAuthorization(AuthPolicies.AnyMember);

        group.MapPost("/{id:guid}/receipt", UploadExpenseReceiptAsync)
            .WithName("UploadExpenseReceipt")
            .RequireAuthorization(AuthPolicies.AnyMember)
            .DisableAntiforgery();

        return app;
    }

    private static async Task<IResult> ListExpensesAsync(
        AppDbContext db,
        Guid? matterId,
        Guid? userId,
        bool? billableOnly,
        bool? unbilledOnly,
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        IQueryable<Expense> query = db.Expenses.AsNoTracking();

        if (matterId.HasValue)
        {
            query = query.Where(e => e.MatterId == matterId.Value);
        }

        if (userId.HasValue)
        {
            query = query.Where(e => e.UserId == userId.Value);
        }

        if (billableOnly == true)
        {
            query = query.Where(e => e.IsBillable);
        }

        if (unbilledOnly == true)
        {
            query = query.Where(e => e.InvoiceLineId == null);
        }

        if (from.HasValue)
        {
            query = query.Where(e => e.ExpenseDate >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(e => e.ExpenseDate <= to.Value);
        }

        var items = await query
            .Include(e => e.Matter)
            .Include(e => e.User)
            .Include(e => e.ReceiptAttachment)
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .ToListAsync(ct);

        return Results.Ok(items.Select(ToDto).ToList());
    }

    private static async Task<IResult> GetExpenseAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct)
    {
        var expense = await db.Expenses
            .AsNoTracking()
            .Include(e => e.Matter)
            .Include(e => e.User)
            .Include(e => e.ReceiptAttachment)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

        if (expense is null)
        {
            return DomainError.NotFound("expense.not_found", "Expense not found.").ToHttpResult();
        }

        return Results.Ok(ToDto(expense));
    }

    private static async Task<IResult> CreateExpenseAsync(
        CreateExpenseRequest request,
        IValidator<CreateExpenseRequest> validator,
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
                "Invalid expense payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var firmId = tenantContext.RequireFirmId();
        var currentUserId = tenantContext.RequireUserId();
        var targetUserId = request.UserId ?? currentUserId;

        if (targetUserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "expense.forbidden",
                "Only FirmAdmin or Billing users can log expenses on behalf of another user.").ToHttpResult();
        }

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == request.MatterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        var userExists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == targetUserId && u.FirmId == firmId, ct);
        if (!userExists)
        {
            return DomainError.NotFound("user.not_found", "User not found.").ToHttpResult();
        }

        if (request.ReceiptAttachmentId is Guid attachmentId)
        {
            var attachmentExists = await db.Attachments.AsNoTracking().AnyAsync(a => a.Id == attachmentId, ct);
            if (!attachmentExists)
            {
                return DomainError.NotFound("attachment.not_found", "Receipt attachment not found.").ToHttpResult();
            }
        }

        var now = clock.UtcNow;
        var expense = new Expense
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            MatterId = request.MatterId,
            UserId = targetUserId,
            ExpenseDate = request.ExpenseDate,
            Category = request.Category.Trim(),
            Description = request.Description.Trim(),
            Amount = Money.RoundStorage(request.Amount),
            IsBillable = request.IsBillable,
            ReceiptAttachmentId = request.ReceiptAttachmentId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "expense.created",
                nameof(Expense),
                expense.Id,
                new { expense.MatterId, expense.UserId, expense.Category, expense.Amount, expense.ReceiptAttachmentId }),
            ct);

        var loaded = await LoadDtoAsync(db, expense.Id, ct);
        return Results.Created($"/api/expenses/{expense.Id}", loaded);
    }

    private static async Task<IResult> UpdateExpenseAsync(
        Guid id,
        UpdateExpenseRequest request,
        IValidator<UpdateExpenseRequest> validator,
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
                "Invalid expense payload.",
                new Dictionary<string, string[]>(validation.ToDictionary())).ToHttpResult();
        }

        var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (expense is null)
        {
            return DomainError.NotFound("expense.not_found", "Expense not found.").ToHttpResult();
        }

        if (expense.InvoiceLineId.HasValue)
        {
            return DomainError.Conflict(
                "expense.already_billed",
                "Billed expenses cannot be edited.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        if (expense.UserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "expense.forbidden",
                "You can only edit your own unbilled expenses.").ToHttpResult();
        }

        var matterExists = await db.Matters.AsNoTracking().AnyAsync(m => m.Id == request.MatterId, ct);
        if (!matterExists)
        {
            return DomainError.NotFound("matter.not_found", "Matter not found.").ToHttpResult();
        }

        if (request.ReceiptAttachmentId is Guid attachmentId)
        {
            var attachmentExists = await db.Attachments.AsNoTracking().AnyAsync(a => a.Id == attachmentId, ct);
            if (!attachmentExists)
            {
                return DomainError.NotFound("attachment.not_found", "Receipt attachment not found.").ToHttpResult();
            }
        }

        expense.MatterId = request.MatterId;
        expense.ExpenseDate = request.ExpenseDate;
        expense.Category = request.Category.Trim();
        expense.Description = request.Description.Trim();
        expense.Amount = Money.RoundStorage(request.Amount);
        expense.IsBillable = request.IsBillable;
        expense.ReceiptAttachmentId = request.ReceiptAttachmentId;
        expense.UpdatedAt = clock.UtcNow;

        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "expense.updated",
                nameof(Expense),
                expense.Id,
                new { expense.MatterId, expense.Category, expense.Amount, expense.ReceiptAttachmentId }),
            ct);

        var loaded = await LoadDtoAsync(db, expense.Id, ct);
        return Results.Ok(loaded);
    }

    private static async Task<IResult> DeleteExpenseAsync(
        Guid id,
        AppDbContext db,
        ITenantContext tenantContext,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (expense is null)
        {
            return DomainError.NotFound("expense.not_found", "Expense not found.").ToHttpResult();
        }

        if (expense.InvoiceLineId.HasValue)
        {
            return DomainError.Conflict(
                "expense.already_billed",
                "Billed expenses cannot be deleted.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        if (expense.UserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "expense.forbidden",
                "You can only delete your own unbilled expenses.").ToHttpResult();
        }

        db.Expenses.Remove(expense);
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent("expense.deleted", nameof(Expense), id),
            ct);

        return Results.NoContent();
    }

    private static async Task<IResult> UploadExpenseReceiptAsync(
        Guid id,
        IFormFile? file,
        AppDbContext db,
        IFileStorage storage,
        ITenantContext tenantContext,
        IClock clock,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var expense = await db.Expenses.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (expense is null)
        {
            return DomainError.NotFound("expense.not_found", "Expense not found.").ToHttpResult();
        }

        if (expense.InvoiceLineId.HasValue)
        {
            return DomainError.Conflict(
                "expense.already_billed",
                "Billed expenses cannot be edited.").ToHttpResult();
        }

        var currentUserId = tenantContext.RequireUserId();
        if (expense.UserId != currentUserId && !HasBillingAccess(tenantContext.Role))
        {
            return DomainError.Forbidden(
                "expense.forbidden",
                "You can only upload receipts for your own unbilled expenses.").ToHttpResult();
        }

        var uploadResult = await AttachmentEndpoints.SaveValidatedFileAsync(
            file, db, storage, tenantContext, clock, audit, ct);
        if (!uploadResult.IsSuccess)
        {
            return uploadResult.Error!.ToHttpResult();
        }

        expense.ReceiptAttachmentId = uploadResult.Value!.Id;
        expense.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);

        var loaded = await LoadDtoAsync(db, expense.Id, ct);
        return Results.Ok(loaded);
    }

    private static bool HasBillingAccess(string? role) =>
        string.Equals(role, AuthPolicies.FirmAdmin, StringComparison.Ordinal) ||
        string.Equals(role, AuthPolicies.Billing, StringComparison.Ordinal);

    private static async Task<ExpenseDto> LoadDtoAsync(AppDbContext db, Guid id, CancellationToken ct)
    {
        var loaded = await db.Expenses
            .AsNoTracking()
            .Include(e => e.Matter)
            .Include(e => e.User)
            .Include(e => e.ReceiptAttachment)
            .FirstAsync(e => e.Id == id, ct);

        return ToDto(loaded);
    }

    private static ExpenseDto ToDto(Expense e) => new(
        e.Id,
        e.MatterId,
        e.Matter?.Code,
        e.Matter?.Title,
        e.UserId,
        e.User?.FullName,
        e.ExpenseDate,
        e.Category,
        e.Description,
        e.Amount,
        e.IsBillable,
        e.ReceiptAttachmentId,
        e.ReceiptAttachment?.FileName,
        e.ReceiptAttachment?.ContentType,
        e.InvoiceLineId,
        e.CreatedAt,
        e.UpdatedAt);
}
