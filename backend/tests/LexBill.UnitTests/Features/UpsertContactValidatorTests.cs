using LexBill.Api.Features.Contacts;

namespace LexBill.UnitTests.Features;

public sealed class UpsertContactValidatorTests
{
    private readonly UpsertContactValidator _validator = new();

    [Fact]
    public void Valid_person_passes()
    {
        var result = _validator.Validate(new UpsertContactRequest(
            Type: "Person",
            FirstName: "Maria",
            LastName: "Santos",
            OrganizationName: "Santos Holdings",
            Email: "maria@santos.test",
            Phone: "+1-555-0101",
            Address: "100 Main St",
            Notes: "VIP"));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Valid_organization_passes()
    {
        var result = _validator.Validate(new UpsertContactRequest(
            Type: "Organization",
            FirstName: null,
            LastName: null,
            OrganizationName: "Apex Logistics Corp",
            Email: "legal@apex.test",
            Phone: null,
            Address: null,
            Notes: null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Person_missing_first_or_last_name_fails()
    {
        var result = _validator.Validate(new UpsertContactRequest(
            Type: "Person",
            FirstName: "Maria",
            LastName: "",
            OrganizationName: null,
            Email: null,
            Phone: null,
            Address: null,
            Notes: null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertContactRequest.LastName));
    }

    [Fact]
    public void Organization_missing_organization_name_fails()
    {
        var result = _validator.Validate(new UpsertContactRequest(
            Type: "Organization",
            FirstName: null,
            LastName: null,
            OrganizationName: "   ",
            Email: null,
            Phone: null,
            Address: null,
            Notes: null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertContactRequest.OrganizationName));
    }

    [Fact]
    public void Invalid_type_and_email_fail()
    {
        var result = _validator.Validate(new UpsertContactRequest(
            Type: "Unknown",
            FirstName: "A",
            LastName: "B",
            OrganizationName: "Org",
            Email: "bad-email",
            Phone: null,
            Address: null,
            Notes: null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertContactRequest.Type));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpsertContactRequest.Email));
    }
}
