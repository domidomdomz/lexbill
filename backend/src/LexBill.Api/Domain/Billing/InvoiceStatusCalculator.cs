using LexBill.Api.Common.Errors;

namespace LexBill.Api.Domain.Billing;

public enum InvoiceStatus
{
    Draft = 0,
    Finalized = 1,
    Sent = 2,
    PartiallyPaid = 3,
    Paid = 4,
    Void = 5,
}

public static class InvoiceStatusCalculator
{
    public static InvoiceStatus RecalculateForPayments(
        InvoiceStatus currentStatus,
        decimal totalAmount,
        decimal totalAllocated,
        bool wasSent)
    {
        if (currentStatus is InvoiceStatus.Draft or InvoiceStatus.Void)
        {
            return currentStatus;
        }

        var total = Money.RoundCurrency(totalAmount);
        var allocated = Money.RoundCurrency(totalAllocated);

        if (total <= 0m || allocated >= total)
        {
            return InvoiceStatus.Paid;
        }

        if (allocated > 0m)
        {
            return InvoiceStatus.PartiallyPaid;
        }

        return wasSent ? InvoiceStatus.Sent : InvoiceStatus.Finalized;
    }

    public static Result<InvoiceStatus> CanVoid(InvoiceStatus currentStatus, decimal activeAllocatedAmount)
    {
        if (currentStatus == InvoiceStatus.Void)
        {
            return Result<InvoiceStatus>.Failure(
                DomainError.Conflict("invoice.already_void", "Invoice is already void."));
        }

        if (currentStatus == InvoiceStatus.Draft)
        {
            return Result<InvoiceStatus>.Failure(
                DomainError.Conflict("invoice.draft_cannot_void", "Draft invoices should be deleted rather than voided."));
        }

        if (activeAllocatedAmount > 0m)
        {
            return Result<InvoiceStatus>.Failure(
                DomainError.Conflict("invoice.void_blocked", "Cannot void an invoice with active payment allocations."));
        }

        return Result<InvoiceStatus>.Success(InvoiceStatus.Void);
    }
}
