namespace LexBill.Api.Features.Invoices;

public sealed record ManualInvoiceLineRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    DateOnly? EntryDate = null);

public sealed record CreateDraftInvoiceRequest(
    Guid MatterId,
    IReadOnlyList<Guid>? TimeEntryIds = null,
    IReadOnlyList<Guid>? ExpenseIds = null,
    IReadOnlyList<ManualInvoiceLineRequest>? ManualLines = null,
    DateOnly? IssueDate = null,
    DateOnly? DueDate = null,
    decimal DiscountAmount = 0m,
    decimal? TaxPercent = null,
    string? Notes = null,
    string? PaymentInstructions = null);

public sealed record UpdateDraftInvoiceRequest(
    DateOnly IssueDate,
    DateOnly DueDate,
    decimal DiscountAmount,
    decimal? TaxPercent = null,
    string? Notes = null,
    string? PaymentInstructions = null,
    uint? ExpectedVersion = null);

public sealed record InvoiceLineDto(
    Guid Id,
    string LineType,
    int SortOrder,
    DateOnly? EntryDate,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount,
    Guid? SourceTimeEntryId,
    Guid? SourceExpenseId);

public sealed record InvoiceListItemDto(
    Guid Id,
    string? InvoiceNumber,
    string Status,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid ClientContactId,
    string? ClientName,
    DateOnly IssueDate,
    DateOnly DueDate,
    string CurrencyCode,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record InvoiceDetailDto(
    Guid Id,
    string? InvoiceNumber,
    string Status,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid ClientContactId,
    string? ClientName,
    string? ClientEmail,
    DateOnly IssueDate,
    DateOnly DueDate,
    string CurrencyCode,
    string TaxLabel,
    decimal TaxPercent,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    string? Notes,
    string? PaymentInstructions,
    string? PublicToken,
    Guid? PdfAttachmentId,
    DateTimeOffset? FinalizedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    uint Version,
    IReadOnlyList<InvoiceLineDto> Lines,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
