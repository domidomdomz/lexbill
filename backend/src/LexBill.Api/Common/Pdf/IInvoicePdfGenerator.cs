namespace LexBill.Api.Common.Pdf;

public sealed record FirmInvoiceSnapshot(
    string Name,
    string? Address,
    string? TaxId,
    string AccentColorHex,
    string CurrencyCode,
    string TaxLabel,
    Guid? LogoAttachmentId);

public sealed record ClientInvoiceSnapshot(
    string DisplayName,
    string? Email,
    string? Phone,
    string? Address);

public sealed record InvoicePdfLineItem(
    DateOnly? EntryDate,
    string LineType,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount);

public sealed record InvoicePdfModel(
    string InvoiceNumber,
    string Status,
    DateOnly IssueDate,
    DateOnly DueDate,
    string? MatterCode,
    string? MatterTitle,
    FirmInvoiceSnapshot Firm,
    ClientInvoiceSnapshot Client,
    byte[]? FirmLogoBytes,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal TaxPercent,
    decimal TaxAmount,
    decimal TotalAmount,
    string? Notes,
    string? PaymentInstructions,
    IReadOnlyList<InvoicePdfLineItem> Lines);

public interface IInvoicePdfGenerator
{
    byte[] Generate(InvoicePdfModel model);
}
