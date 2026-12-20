namespace LexBill.Api.Domain.Billing;

public static class InvoiceNumbering
{
    public const string DefaultPrefix = "INV-";

    public static string Format(string? prefix, int year, int sequence)
    {
        if (year is < 1900 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Year must be between 1900 and 9999.");
        }

        if (sequence < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), "Sequence must be at least 1.");
        }

        var normalizedPrefix = string.IsNullOrWhiteSpace(prefix) ? DefaultPrefix : prefix.Trim();
        return $"{normalizedPrefix}{year:D4}-{sequence:D4}";
    }
}
