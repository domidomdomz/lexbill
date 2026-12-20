using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class MoneyTests
{
    [Theory]
    [InlineData(10.005, 10.01)]
    [InlineData(10.015, 10.02)]
    [InlineData(10.025, 10.03)]
    [InlineData(-10.005, -10.01)]
    [InlineData(0.004, 0.00)]
    public void RoundCurrency_uses_midpoint_away_from_zero_to_2_decimals(decimal input, decimal expected)
    {
        Assert.Equal(expected, Money.RoundCurrency(input));
    }

    [Theory]
    [InlineData(1.23455, 1.2346)]
    [InlineData(1.23454, 1.2345)]
    [InlineData(-1.23455, -1.2346)]
    public void RoundStorage_uses_midpoint_away_from_zero_to_4_decimals(decimal input, decimal expected)
    {
        Assert.Equal(expected, Money.RoundStorage(input));
    }

    [Fact]
    public void Arithmetic_preserves_decimal_19_4_precision()
    {
        var a = Money.From(100.12345m);
        var b = Money.From(25.00004m);

        Assert.Equal(100.1235m, a.Amount);
        Assert.Equal(125.1235m, (a + b).Amount);
        Assert.Equal(75.1235m, (a - b).Amount);
        Assert.Equal(100.12m, a.RoundToCents().Amount);
    }

    [Fact]
    public void Multiply_rounds_currency_away_from_zero()
    {
        var result = Money.Multiply(0.3m, 333.35m); // 100.005 -> 100.01
        Assert.Equal(100.01m, result.Amount);
    }

    [Fact]
    public void Comparisons_work_as_expected()
    {
        var low = Money.From(10m);
        var high = Money.From(20m);

        Assert.True(low < high);
        Assert.True(low <= high);
        Assert.True(high > low);
        Assert.True(high >= low);
        Assert.Equal(Money.Zero, Money.From(0m));
    }
}
