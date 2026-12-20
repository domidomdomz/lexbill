using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class InvoiceNumberingTests
{
    [Theory]
    [InlineData("INV-", 2026, 1, "INV-2026-0001")]
    [InlineData("INV-", 2026, 42, "INV-2026-0042")]
    [InlineData("INV-", 2026, 10000, "INV-2026-10000")]
    [InlineData("LEX-", 2026, 7, "LEX-2026-0007")]
    [InlineData("", 2026, 1, "INV-2026-0001")]
    public void Format_produces_expected_invoice_number(string prefix, int year, int sequence, string expected)
    {
        Assert.Equal(expected, InvoiceNumbering.Format(prefix, year, sequence));
    }

    [Fact]
    public void Format_throws_for_invalid_year_or_sequence()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceNumbering.Format("INV-", 2026, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceNumbering.Format("INV-", 2026, -5));
        Assert.Throws<ArgumentOutOfRangeException>(() => InvoiceNumbering.Format("INV-", 1899, 1));
    }
}
