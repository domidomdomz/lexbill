using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class Lead : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid LeadStageId { get; set; }
    public Guid? AssignedAttorneyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal? EstimatedValue { get; set; }
    public string? Source { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Firm? Firm { get; set; }
    public Contact? Contact { get; set; }
    public LeadStage? LeadStage { get; set; }
    public AppUser? AssignedAttorney { get; set; }
    public ICollection<ActivityNote> ActivityNotes { get; set; } = [];
}
