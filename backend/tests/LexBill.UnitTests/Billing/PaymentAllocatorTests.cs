using LexBill.Api.Domain.Billing;

namespace LexBill.UnitTests.Billing;

public class PaymentAllocatorTests
{
    [Fact]
    public void ValidateAndPlan_succeeds_for_valid_multi_invoice_allocation()
    {
        var inv1 = Guid.NewGuid();
        var inv2 = Guid.NewGuid();
        var invoices = new[]
        {
            new OpenInvoiceBalance(inv1, 500m, IsOpen: true),
            new OpenInvoiceBalance(inv2, 300m, IsOpen: true),
        };
        var requests = new[]
        {
            new AllocationRequest(inv1, 500m),
            new AllocationRequest(inv2, 200m),
        };

        var result = PaymentAllocator.ValidateAndPlan(1000m, invoices, requests);

        Assert.True(result.IsSuccess);
        Assert.Equal(700m, result.Value!.TotalAllocated);
        Assert.Equal(300m, result.Value.RemainingPaymentUnallocated);
        Assert.Equal(2, result.Value.Allocations.Count);
    }

    [Fact]
    public void ValidateAndPlan_returns_409_when_allocation_exceeds_invoice_balance()
    {
        var inv1 = Guid.NewGuid();
        var result = PaymentAllocator.ValidateAndPlan(
            1000m,
            [new OpenInvoiceBalance(inv1, 250m, IsOpen: true)],
            [new AllocationRequest(inv1, 250.01m)]);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.Error!.StatusCode);
        Assert.Equal("payment.exceeds_invoice_balance", result.Error.Code);
    }

    [Fact]
    public void ValidateAndPlan_returns_409_when_total_exceeds_remaining_payment()
    {
        var inv1 = Guid.NewGuid();
        var inv2 = Guid.NewGuid();
        var result = PaymentAllocator.ValidateAndPlan(
            400m,
            [
                new OpenInvoiceBalance(inv1, 300m, IsOpen: true),
                new OpenInvoiceBalance(inv2, 300m, IsOpen: true),
            ],
            [
                new AllocationRequest(inv1, 250m),
                new AllocationRequest(inv2, 200m),
            ]);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.Error!.StatusCode);
        Assert.Equal("payment.exceeds_payment_balance", result.Error.Code);
    }

    [Fact]
    public void ValidateAndPlan_returns_409_when_invoice_is_not_open()
    {
        var inv1 = Guid.NewGuid();
        var result = PaymentAllocator.ValidateAndPlan(
            500m,
            [new OpenInvoiceBalance(inv1, 500m, IsOpen: false)],
            [new AllocationRequest(inv1, 100m)]);

        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.Error!.StatusCode);
        Assert.Equal("payment.invoice_not_open", result.Error.Code);
    }

    [Fact]
    public void ValidateAndPlan_returns_404_for_unknown_invoice_and_400_for_invalid_requests()
    {
        var missing = PaymentAllocator.ValidateAndPlan(
            500m,
            [],
            [new AllocationRequest(Guid.NewGuid(), 100m)]);
        Assert.False(missing.IsSuccess);
        Assert.Equal(404, missing.Error!.StatusCode);

        var empty = PaymentAllocator.ValidateAndPlan(500m, [], []);
        Assert.False(empty.IsSuccess);
        Assert.Equal(400, empty.Error!.StatusCode);

        var inv1 = Guid.NewGuid();
        var nonPositive = PaymentAllocator.ValidateAndPlan(
            500m,
            [new OpenInvoiceBalance(inv1, 500m, IsOpen: true)],
            [new AllocationRequest(inv1, 0m)]);
        Assert.False(nonPositive.IsSuccess);
        Assert.Equal(400, nonPositive.Error!.StatusCode);
    }
}
