using LexBill.Api.Common.Errors;

namespace LexBill.Api.Domain.Billing;

public sealed record InvoiceLineInput(decimal Quantity, decimal UnitPrice);

public sealed record InvoiceTotals(
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal TaxPercent,
    decimal TaxAmount,
    decimal TotalAmount);

public static class InvoiceCalculator
{
    public static decimal CalculateLineAmount(decimal quantity, decimal unitPrice) =>
        Money.RoundCurrency(quantity * unitPrice);

    public static Result<InvoiceTotals> Calculate(
        IEnumerable<InvoiceLineInput> lines,
        decimal discountAmount,
        decimal taxPercent) =>
        Calculate(lines.Select(l => CalculateLineAmount(l.Quantity, l.UnitPrice)), discountAmount, taxPercent);

    public static Result<InvoiceTotals> Calculate(
        IEnumerable<decimal> lineAmounts,
        decimal discountAmount,
        decimal taxPercent)
    {
        if (discountAmount < 0m)
        {
            return Result<InvoiceTotals>.Failure(
                DomainError.Unprocessable("invoice.invalid_discount", "Discount amount cannot be negative."));
        }

        if (taxPercent < 0m || taxPercent > 100m)
        {
            return Result<InvoiceTotals>.Failure(
                DomainError.Unprocessable("invoice.invalid_tax_percent", "Tax percent must be between 0 and 100."));
        }

        var subtotal = Money.RoundCurrency(lineAmounts.Sum());
        var normalizedDiscount = Money.RoundCurrency(discountAmount);

        if (normalizedDiscount > subtotal)
        {
            return Result<InvoiceTotals>.Failure(
                DomainError.Unprocessable("invoice.invalid_discount", "Discount amount cannot exceed invoice subtotal."));
        }

        var taxableAmount = Money.RoundCurrency(subtotal - normalizedDiscount);
        var taxAmount = Money.RoundCurrency(taxableAmount * (taxPercent / 100m));
        var totalAmount = Money.RoundCurrency(taxableAmount + taxAmount);

        return Result<InvoiceTotals>.Success(new InvoiceTotals(
            subtotal,
            normalizedDiscount,
            taxableAmount,
            taxPercent,
            taxAmount,
            totalAmount));
    }
}
