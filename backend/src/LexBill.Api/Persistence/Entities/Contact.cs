using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public enum ContactType
{
    Person = 0,
    Organization = 1,
}

public sealed class Contact : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public ContactType Type { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? OrganizationName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Firm? Firm { get; set; }
}
