using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public enum InvoiceLineType
{
    Time = 0,
    Expense = 1,
    Manual = 2,
}

public sealed class InvoiceLine : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid InvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public int SortOrder { get; set; }
    public DateOnly? EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public Guid? SourceTimeEntryId { get; set; }
    public Guid? SourceExpenseId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Firm? Firm { get; set; }
    public Invoice? Invoice { get; set; }
}
