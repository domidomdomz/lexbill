using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class AgingBucketsTests
{
    private static readonly DateOnly AsOf = new(2026, 12, 20);

    [Theory]
    [InlineData(0, AgingBucket.Current)]
    [InlineData(-10, AgingBucket.Current)]
    [InlineData(1, AgingBucket.Days1To30)]
    [InlineData(30, AgingBucket.Days1To30)]
    [InlineData(31, AgingBucket.Days31To60)]
    [InlineData(60, AgingBucket.Days31To60)]
    [InlineData(61, AgingBucket.Days61To90)]
    [InlineData(90, AgingBucket.Days61To90)]
    [InlineData(91, AgingBucket.Days90Plus)]
    public void Classify_assigns_exact_aging_bucket_boundaries(int daysPastDue, AgingBucket expected)
    {
        var dueDate = AsOf.AddDays(-daysPastDue);
        Assert.Equal(expected, AgingBuckets.Classify(dueDate, AsOf));
    }

    [Fact]
    public void Summarize_totals_each_bucket_and_grand_total()
    {
        var items = new[]
        {
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(5), 100.00m),
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(-15), 250.50m),
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(-45), 300.00m),
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(-75), 400.25m),
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(-120), 500.00m),
            new AgingInvoiceItem(Guid.NewGuid(), AsOf.AddDays(-10), 0.00m),
        };

        var summary = AgingBuckets.Summarize(items, AsOf);

        Assert.Equal(100.00m, summary.Current);
        Assert.Equal(250.50m, summary.Days1To30);
        Assert.Equal(300.00m, summary.Days31To60);
        Assert.Equal(400.25m, summary.Days61To90);
        Assert.Equal(500.00m, summary.Days90Plus);
        Assert.Equal(1550.75m, summary.Total);
    }
}
