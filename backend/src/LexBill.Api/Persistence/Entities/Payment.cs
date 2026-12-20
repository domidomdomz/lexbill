using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public enum PaymentMethod
{
    BankTransfer = 0,
    Check = 1,
    Card = 2,
    Cash = 3,
    Other = 4,
}

public sealed class Payment : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid ClientContactId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public PaymentMethod Method { get; set; } = PaymentMethod.BankTransfer;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Maps to PostgreSQL system column `xmin` via IsRowVersion() for optimistic concurrency.
    public uint Version { get; set; }

    public Firm? Firm { get; set; }
    public Contact? ClientContact { get; set; }
    public AppUser? RecordedByUser { get; set; }
    public ICollection<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
}
