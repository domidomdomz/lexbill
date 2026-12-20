namespace LexBill.Api.Domain.Billing;

public static class TimeRounding
{
    public static readonly decimal[] AllowedIncrements = [0.10m, 0.25m];

    public static decimal RoundUpHours(decimal rawHours, decimal incrementHours)
    {
        if (rawHours < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(rawHours), "Hours cannot be negative.");
        }

        if (incrementHours <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(incrementHours), "Time increment must be positive.");
        }

        if (rawHours == 0m)
        {
            return 0.00m;
        }

        var increments = Math.Ceiling(rawHours / incrementHours);
        return Math.Round(increments * incrementHours, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal RoundUpDuration(TimeSpan duration, decimal incrementHours)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration cannot be negative.");
        }

        if (duration == TimeSpan.Zero)
        {
            return 0.00m;
        }

        var rawHours = (decimal)duration.TotalSeconds / 3600m;
        return RoundUpHours(rawHours, incrementHours);
    }

    public static decimal CalculateBillableAmount(decimal roundedHours, decimal hourlyRate) =>
        Money.RoundCurrency(roundedHours * hourlyRate);
}
