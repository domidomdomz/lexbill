using LexBill.Api.Features.Leads;

namespace LexBill.UnitTests.Features;

public sealed class LeadValidatorsTests
{
    private readonly UpsertLeadValidator _upsertValidator = new();
    private readonly MoveLeadStageValidator _moveStageValidator = new();
    private readonly CreateActivityNoteValidator _noteValidator = new();

    [Fact]
    public void Valid_upsert_lead_passes()
    {
        var result = _upsertValidator.Validate(new UpsertLeadRequest(
            Title: "Commercial Lease Dispute",
            LeadStageId: Guid.NewGuid(),
            ContactId: Guid.NewGuid(),
            AssignedAttorneyId: Guid.NewGuid(),
            EstimatedValue: 15000m,
            Source: "Referral",
            Description: "Initial intake call completed."));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Upsert_lead_rejects_empty_title_empty_stage_and_negative_value()
    {
        var result = _upsertValidator.Validate(new UpsertLeadRequest(
            Title: "   ",
            LeadStageId: Guid.Empty,
            ContactId: null,
            AssignedAttorneyId: null,
            EstimatedValue: -100m,
            Source: null,
            Description: null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertLeadRequest.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertLeadRequest.LeadStageId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertLeadRequest.EstimatedValue));
    }

    [Fact]
    public void Move_lead_stage_rejects_empty_stage_id()
    {
        var result = _moveStageValidator.Validate(new MoveLeadStageRequest(Guid.Empty));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(MoveLeadStageRequest.LeadStageId));
    }

    [Fact]
    public void Create_activity_note_rejects_empty_body_and_accepts_valid_body()
    {
        var invalid = _noteValidator.Validate(new CreateActivityNoteRequest("   "));
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(CreateActivityNoteRequest.Body));

        var valid = _noteValidator.Validate(new CreateActivityNoteRequest("Spoke with prospect regarding retainer."));
        Assert.True(valid.IsValid);
    }
}
