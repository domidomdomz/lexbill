namespace LexBill.Api.Features.Expenses;

public sealed record ExpenseDto(
    Guid Id,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid UserId,
    string? UserFullName,
    DateOnly ExpenseDate,
    string Category,
    string Description,
    decimal Amount,
    bool IsBillable,
    Guid? ReceiptAttachmentId,
    string? ReceiptFileName,
    string? ReceiptContentType,
    Guid? InvoiceLineId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateExpenseRequest(
    Guid MatterId,
    DateOnly ExpenseDate,
    string Category,
    string Description,
    decimal Amount,
    bool IsBillable = true,
    Guid? ReceiptAttachmentId = null,
    Guid? UserId = null);

public sealed record UpdateExpenseRequest(
    Guid MatterId,
    DateOnly ExpenseDate,
    string Category,
    string Description,
    decimal Amount,
    bool IsBillable = true,
    Guid? ReceiptAttachmentId = null);
