using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class PaymentAllocation : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset AllocatedAt { get; set; }
    public Guid AllocatedByUserId { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
    public Guid? ReversedByUserId { get; set; }
    public string? ReversalReason { get; set; }

    public Firm? Firm { get; set; }
    public Payment? Payment { get; set; }
    public Invoice? Invoice { get; set; }
    public AppUser? AllocatedByUser { get; set; }
    public AppUser? ReversedByUser { get; set; }
}
