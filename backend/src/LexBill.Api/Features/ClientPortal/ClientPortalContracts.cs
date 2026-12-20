namespace LexBill.Api.Features.ClientPortal;

public sealed record PublicInvoiceFirmDto(
    string Name,
    string? Address,
    string? TaxId,
    string AccentColorHex,
    bool HasLogo,
    string? LogoUrl);

public sealed record PublicInvoiceClientDto(
    string DisplayName,
    string? Email,
    string? Phone,
    string? Address);

public sealed record PublicInvoiceLineDto(
    string LineType,
    int SortOrder,
    DateOnly? EntryDate,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount);

public sealed record PublicInvoiceDto(
    string InvoiceNumber,
    string Status,
    DateOnly IssueDate,
    DateOnly DueDate,
    string? MatterCode,
    string? MatterTitle,
    string CurrencyCode,
    string TaxLabel,
    decimal TaxPercent,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal BalanceDue,
    string? Notes,
    string? PaymentInstructions,
    DateTimeOffset? FinalizedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? VoidedAt,
    PublicInvoiceFirmDto Firm,
    PublicInvoiceClientDto Client,
    IReadOnlyList<PublicInvoiceLineDto> Lines,
    string PdfDownloadUrl);
