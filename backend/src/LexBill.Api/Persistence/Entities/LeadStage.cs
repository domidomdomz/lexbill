using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class LeadStage : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsWon { get; set; }
    public bool IsLost { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Firm? Firm { get; set; }
}
