using LexBill.Api.Common.Errors;

namespace LexBill.Api.Domain.Billing;

public sealed record OpenInvoiceBalance(Guid InvoiceId, decimal RemainingBalance, bool IsOpen);

public sealed record AllocationRequest(Guid InvoiceId, decimal Amount);

public sealed record AllocationPlan(
    IReadOnlyList<AllocationRequest> Allocations,
    decimal TotalAllocated,
    decimal RemainingPaymentUnallocated);

public static class PaymentAllocator
{
    public static Result<AllocationPlan> ValidateAndPlan(
        decimal paymentRemainingUnallocated,
        IReadOnlyCollection<OpenInvoiceBalance> invoices,
        IReadOnlyCollection<AllocationRequest> requests)
    {
        if (requests.Count == 0)
        {
            return Result<AllocationPlan>.Failure(
                DomainError.Validation("At least one invoice allocation is required."));
        }

        var invoiceById = invoices.ToDictionary(i => i.InvoiceId);
        var seenInvoiceIds = new HashSet<Guid>();
        var planned = new List<AllocationRequest>(requests.Count);
        var totalAllocated = 0m;

        foreach (var request in requests)
        {
            if (!seenInvoiceIds.Add(request.InvoiceId))
            {
                return Result<AllocationPlan>.Failure(
                    DomainError.Validation("Duplicate invoice allocation in the same request."));
            }

            var amount = Money.RoundCurrency(request.Amount);
            if (amount <= 0m)
            {
                return Result<AllocationPlan>.Failure(
                    DomainError.Validation("Allocation amount must be greater than zero."));
            }

            if (!invoiceById.TryGetValue(request.InvoiceId, out var invoice))
            {
                return Result<AllocationPlan>.Failure(
                    DomainError.NotFound("invoice.not_found", $"Invoice '{request.InvoiceId}' was not found."));
            }

            if (!invoice.IsOpen)
            {
                return Result<AllocationPlan>.Failure(
                    DomainError.Conflict("payment.invoice_not_open", "Cannot allocate payment to an invoice that is not open."));
            }

            var invoiceRemaining = Money.RoundCurrency(invoice.RemainingBalance);
            if (amount > invoiceRemaining)
            {
                return Result<AllocationPlan>.Failure(
                    DomainError.Conflict("payment.exceeds_invoice_balance", "Allocation amount exceeds the invoice's remaining balance."));
            }

            totalAllocated = Money.RoundCurrency(totalAllocated + amount);
            planned.Add(new AllocationRequest(request.InvoiceId, amount));
        }

        var availablePayment = Money.RoundCurrency(paymentRemainingUnallocated);
        if (totalAllocated > availablePayment)
        {
            return Result<AllocationPlan>.Failure(
                DomainError.Conflict("payment.exceeds_payment_balance", "Total allocations exceed the payment's remaining unallocated balance."));
        }

        var remainingAfter = Money.RoundCurrency(availablePayment - totalAllocated);
        return Result<AllocationPlan>.Success(new AllocationPlan(planned, totalAllocated, remainingAfter));
    }
}
