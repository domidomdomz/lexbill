using LexBill.Api.Features.Matters;

namespace LexBill.UnitTests.Features;

public sealed class MatterValidatorsTests
{
    private readonly UpsertMatterValidator _matterValidator = new();
    private readonly UpsertMatterPartyValidator _partyValidator = new();
    private readonly ConvertLeadToMatterValidator _convertValidator = new();

    [Fact]
    public void Valid_upsert_matter_passes()
    {
        var result = _matterValidator.Validate(new UpsertMatterRequest(
            Title: "Acme Corp Acquisition",
            Description: "M&A buy-side representation.",
            ClientContactId: Guid.NewGuid(),
            ResponsibleAttorneyId: Guid.NewGuid(),
            PracticeAreaId: Guid.NewGuid(),
            Status: "Open",
            BillingArrangement: "Hourly",
            FlatFeeAmount: null,
            RetainerTarget: 10000m,
            OpenedDate: new DateOnly(2026, 12, 20),
            ClosedDate: null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Upsert_matter_rejects_invalid_fields()
    {
        var result = _matterValidator.Validate(new UpsertMatterRequest(
            Title: "   ",
            Description: null,
            ClientContactId: Guid.Empty,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            Status: "UnknownStatus",
            BillingArrangement: "Contingency",
            FlatFeeAmount: -50m,
            RetainerTarget: -10m,
            OpenedDate: null,
            ClosedDate: null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.ClientContactId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.Status));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.BillingArrangement));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.FlatFeeAmount));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertMatterRequest.RetainerTarget));
    }

    [Fact]
    public void Upsert_matter_party_validates_name_and_role()
    {
        var invalid = _partyValidator.Validate(new UpsertMatterPartyRequest(
            ContactId: null,
            Name: " ",
            Role: "Judge",
            Notes: null));

        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(UpsertMatterPartyRequest.Name));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(UpsertMatterPartyRequest.Role));

        var valid = _partyValidator.Validate(new UpsertMatterPartyRequest(
            ContactId: null,
            Name: "Globex Corporation",
            Role: "OpposingParty",
            Notes: "Adverse party in lease dispute."));

        Assert.True(valid.IsValid);
    }

    [Fact]
    public void Convert_lead_validator_rejects_invalid_billing_arrangement_and_negative_amounts()
    {
        var invalid = _convertValidator.Validate(new ConvertLeadToMatterRequest(
            Title: null,
            Description: null,
            ClientContactId: null,
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            BillingArrangement: "InvalidArrangement",
            FlatFeeAmount: -1m,
            RetainerTarget: -2m,
            OpenedDate: null));

        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(ConvertLeadToMatterRequest.BillingArrangement));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(ConvertLeadToMatterRequest.FlatFeeAmount));
        Assert.Contains(invalid.Errors, e => e.PropertyName == nameof(ConvertLeadToMatterRequest.RetainerTarget));

        var valid = _convertValidator.Validate(new ConvertLeadToMatterRequest(
            Title: "Converted Matter",
            Description: null,
            ClientContactId: Guid.NewGuid(),
            ResponsibleAttorneyId: null,
            PracticeAreaId: null,
            BillingArrangement: "FlatFee",
            FlatFeeAmount: 5000m,
            RetainerTarget: null,
            OpenedDate: null));

        Assert.True(valid.IsValid);
    }
}
