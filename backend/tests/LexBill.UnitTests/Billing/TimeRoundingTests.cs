using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class TimeRoundingTests
{
    [Theory]
    [InlineData(0, 0.10, 0.00)]
    [InlineData(0.01, 0.10, 0.10)]
    [InlineData(0.10, 0.10, 0.10)]
    [InlineData(0.11, 0.10, 0.20)]
    [InlineData(0.01, 0.25, 0.25)]
    [InlineData(0.25, 0.25, 0.25)]
    [InlineData(0.26, 0.25, 0.50)]
    [InlineData(1.51, 0.25, 1.75)]
    public void RoundUpHours_rounds_up_to_firm_increment(decimal rawHours, decimal increment, decimal expected)
    {
        Assert.Equal(expected, TimeRounding.RoundUpHours(rawHours, increment));
    }

    [Theory]
    [InlineData(0, 0.10, 0.00)]
    [InlineData(1, 0.10, 0.10)]       // 1 second -> 0.10h
    [InlineData(360, 0.10, 0.10)]     // 6 minutes exact -> 0.10h
    [InlineData(361, 0.10, 0.20)]     // 6m 1s -> 0.20h
    [InlineData(420, 0.10, 0.20)]     // 7 minutes -> 0.20h
    [InlineData(900, 0.25, 0.25)]     // 15 minutes exact -> 0.25h
    [InlineData(901, 0.25, 0.50)]     // 15m 1s -> 0.50h
    [InlineData(3600, 0.25, 1.00)]    // 60 minutes exact -> 1.00h
    public void RoundUpDuration_rounds_up_seconds_to_firm_increment(int seconds, decimal increment, decimal expected)
    {
        Assert.Equal(expected, TimeRounding.RoundUpDuration(TimeSpan.FromSeconds(seconds), increment));
    }

    [Fact]
    public void RoundUpHours_throws_for_negative_hours_or_non_positive_increment()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRounding.RoundUpHours(-0.1m, 0.10m));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRounding.RoundUpHours(0.5m, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRounding.RoundUpHours(0.5m, -0.10m));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRounding.RoundUpDuration(TimeSpan.FromSeconds(-1), 0.10m));
    }

    [Fact]
    public void CalculateBillableAmount_rounds_away_from_zero()
    {
        Assert.Equal(100.01m, TimeRounding.CalculateBillableAmount(0.30m, 333.35m));
        Assert.Equal(70.00m, TimeRounding.CalculateBillableAmount(0.20m, 350.00m));
    }
}
