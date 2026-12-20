using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class InvoiceStatusCalculatorTests
{
    [Theory]
    [InlineData(InvoiceStatus.Sent, 500, 0, true, InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.Finalized, 500, 0, false, InvoiceStatus.Finalized)]
    [InlineData(InvoiceStatus.Sent, 500, 200, true, InvoiceStatus.PartiallyPaid)]
    [InlineData(InvoiceStatus.PartiallyPaid, 500, 500, true, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Paid, 500, 200, true, InvoiceStatus.PartiallyPaid)]
    [InlineData(InvoiceStatus.PartiallyPaid, 500, 0, true, InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.PartiallyPaid, 500, 0, false, InvoiceStatus.Finalized)]
    [InlineData(InvoiceStatus.Draft, 500, 0, false, InvoiceStatus.Draft)]
    [InlineData(InvoiceStatus.Void, 500, 0, true, InvoiceStatus.Void)]
    public void RecalculateForPayments_transitions_status_correctly(
        InvoiceStatus current,
        decimal total,
        decimal allocated,
        bool wasSent,
        InvoiceStatus expected)
    {
        var next = InvoiceStatusCalculator.RecalculateForPayments(current, total, allocated, wasSent);
        Assert.Equal(expected, next);
    }

    [Fact]
    public void CanVoid_blocks_invoices_with_active_allocations_or_draft_or_already_void()
    {
        var blocked = InvoiceStatusCalculator.CanVoid(InvoiceStatus.PartiallyPaid, 50m);
        Assert.False(blocked.IsSuccess);
        Assert.Equal(409, blocked.Error!.StatusCode);
        Assert.Equal("invoice.void_blocked", blocked.Error.Code);

        var draft = InvoiceStatusCalculator.CanVoid(InvoiceStatus.Draft, 0m);
        Assert.False(draft.IsSuccess);
        Assert.Equal(409, draft.Error!.StatusCode);

        var alreadyVoid = InvoiceStatusCalculator.CanVoid(InvoiceStatus.Void, 0m);
        Assert.False(alreadyVoid.IsSuccess);
        Assert.Equal(409, alreadyVoid.Error!.StatusCode);

        var allowed = InvoiceStatusCalculator.CanVoid(InvoiceStatus.Sent, 0m);
        Assert.True(allowed.IsSuccess);
        Assert.Equal(InvoiceStatus.Void, allowed.Value);
    }
}
