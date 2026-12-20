namespace LexBill.Api.Domain.Billing;

public enum AgingBucket
{
    Current = 0,
    Days1To30 = 1,
    Days31To60 = 2,
    Days61To90 = 3,
    Days90Plus = 4,
}

public sealed record AgingInvoiceItem(Guid InvoiceId, DateOnly DueDate, decimal BalanceDue);

public sealed record AgingSummary(
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Days90Plus,
    decimal Total);

public static class AgingBuckets
{
    public static AgingBucket Classify(DateOnly dueDate, DateOnly asOfDate)
    {
        var daysPastDue = asOfDate.DayNumber - dueDate.DayNumber;

        return daysPastDue switch
        {
            <= 0 => AgingBucket.Current,
            <= 30 => AgingBucket.Days1To30,
            <= 60 => AgingBucket.Days31To60,
            <= 90 => AgingBucket.Days61To90,
            _ => AgingBucket.Days90Plus,
        };
    }

    public static AgingSummary Summarize(IEnumerable<AgingInvoiceItem> openInvoices, DateOnly asOfDate)
    {
        var current = 0m;
        var d1To30 = 0m;
        var d31To60 = 0m;
        var d61To90 = 0m;
        var d90Plus = 0m;

        foreach (var item in openInvoices)
        {
            var balance = Money.RoundCurrency(item.BalanceDue);
            if (balance <= 0m)
            {
                continue;
            }

            switch (Classify(item.DueDate, asOfDate))
            {
                case AgingBucket.Current:
                    current += balance;
                    break;
                case AgingBucket.Days1To30:
                    d1To30 += balance;
                    break;
                case AgingBucket.Days31To60:
                    d31To60 += balance;
                    break;
                case AgingBucket.Days61To90:
                    d61To90 += balance;
                    break;
                case AgingBucket.Days90Plus:
                    d90Plus += balance;
                    break;
            }
        }

        current = Money.RoundCurrency(current);
        d1To30 = Money.RoundCurrency(d1To30);
        d31To60 = Money.RoundCurrency(d31To60);
        d61To90 = Money.RoundCurrency(d61To90);
        d90Plus = Money.RoundCurrency(d90Plus);
        var total = Money.RoundCurrency(current + d1To30 + d31To60 + d61To90 + d90Plus);

        return new AgingSummary(current, d1To30, d31To60, d61To90, d90Plus, total);
    }
}
