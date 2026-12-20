using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class InvoiceCounter : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public int Year { get; set; }
    public int LastSequence { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Firm? Firm { get; set; }
}
