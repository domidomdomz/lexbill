using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public enum MatterStatus
{
    Open = 0,
    OnHold = 1,
    Closed = 2,
}

public enum BillingArrangement
{
    Hourly = 0,
    FlatFee = 1,
    Retainer = 2,
}

public sealed class Matter : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid ClientContactId { get; set; }
    public Guid? ResponsibleAttorneyId { get; set; }
    public Guid? PracticeAreaId { get; set; }
    public MatterStatus Status { get; set; } = MatterStatus.Open;
    public BillingArrangement BillingArrangement { get; set; } = BillingArrangement.Hourly;
    public decimal? FlatFeeAmount { get; set; }
    public decimal? RetainerTarget { get; set; }
    public DateOnly OpenedDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Firm? Firm { get; set; }
    public Contact? ClientContact { get; set; }
    public AppUser? ResponsibleAttorney { get; set; }
    public PracticeArea? PracticeArea { get; set; }
    public ICollection<MatterParty> Parties { get; set; } = new List<MatterParty>();
}
