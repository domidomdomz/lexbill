using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class Expense : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid MatterId { get; set; }
    public Guid UserId { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsBillable { get; set; } = true;
    public Guid? ReceiptAttachmentId { get; set; }
    public Guid? InvoiceLineId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Firm? Firm { get; set; }
    public Matter? Matter { get; set; }
    public AppUser? User { get; set; }
    public Attachment? ReceiptAttachment { get; set; }
}
