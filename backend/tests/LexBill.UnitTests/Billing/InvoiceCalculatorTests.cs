using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class InvoiceCalculatorTests
{
    [Fact]
    public void Calculate_applies_tax_after_discount_with_away_from_zero_rounding()
    {
        var lines = new[]
        {
            new InvoiceLineInput(2.0m, 350.00m),  // 700.00
            new InvoiceLineInput(1.5m, 200.00m),  // 300.00
        };

        var result = InvoiceCalculator.Calculate(lines, discountAmount: 100.00m, taxPercent: 8.25m);

        Assert.True(result.IsSuccess);
        var totals = result.Value!;
        Assert.Equal(1000.00m, totals.Subtotal);
        Assert.Equal(100.00m, totals.DiscountAmount);
        Assert.Equal(900.00m, totals.TaxableAmount);
        Assert.Equal(74.25m, totals.TaxAmount);
        Assert.Equal(974.25m, totals.TotalAmount);
    }

    [Fact]
    public void Calculate_rounds_tax_midpoint_away_from_zero()
    {
        // Taxable = 10.05, TaxPercent = 10% => 1.005 -> 1.01
        var result = InvoiceCalculator.Calculate([10.05m], discountAmount: 0m, taxPercent: 10m);

        Assert.True(result.IsSuccess);
        Assert.Equal(1.01m, result.Value!.TaxAmount);
        Assert.Equal(11.06m, result.Value.TotalAmount);
    }

    [Fact]
    public void Calculate_rejects_discount_exceeding_subtotal_or_negative()
    {
        var tooHigh = InvoiceCalculator.Calculate([100m], discountAmount: 100.01m, taxPercent: 5m);
        Assert.False(tooHigh.IsSuccess);
        Assert.Equal(422, tooHigh.Error!.StatusCode);

        var negative = InvoiceCalculator.Calculate([100m], discountAmount: -1m, taxPercent: 5m);
        Assert.False(negative.IsSuccess);
        Assert.Equal(422, negative.Error!.StatusCode);
    }

    [Fact]
    public void Calculate_rejects_invalid_tax_percent()
    {
        var negative = InvoiceCalculator.Calculate([100m], discountAmount: 0m, taxPercent: -0.01m);
        Assert.False(negative.IsSuccess);
        Assert.Equal(422, negative.Error!.StatusCode);

        var over100 = InvoiceCalculator.Calculate([100m], discountAmount: 0m, taxPercent: 100.01m);
        Assert.False(over100.IsSuccess);
        Assert.Equal(422, over100.Error!.StatusCode);
    }
}
