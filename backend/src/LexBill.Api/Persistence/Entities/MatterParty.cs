using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public enum MatterPartyRole
{
    Client = 0,
    OpposingParty = 1,
    OpposingCounsel = 2,
    Witness = 3,
    Other = 4,
}

public sealed class MatterParty : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid MatterId { get; set; }
    public Guid? ContactId { get; set; }
    public string Name { get; set; } = string.Empty;
    public MatterPartyRole Role { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Firm? Firm { get; set; }
    public Matter? Matter { get; set; }
    public Contact? Contact { get; set; }
}
