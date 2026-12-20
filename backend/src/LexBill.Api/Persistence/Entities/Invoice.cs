using LexBill.Api.Common.Tenancy;
using LexBill.Api.Domain.Billing;

namespace LexBill.Api.Persistence.Entities;

public sealed class Invoice : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid MatterId { get; set; }
    public Guid ClientContactId { get; set; }
    public string? InvoiceNumber { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string CurrencyCode { get; set; } = "USD";
    public string TaxLabel { get; set; } = "Tax";
    public decimal TaxPercent { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public string? PaymentInstructions { get; set; }
    public string? PublicToken { get; set; }
    public Guid? PdfAttachmentId { get; set; }
    public string? FirmSnapshotJson { get; set; }
    public string? ClientSnapshotJson { get; set; }
    public DateTimeOffset? FinalizedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Maps to PostgreSQL system column `xmin` via IsRowVersion() for optimistic concurrency.
    public uint Version { get; set; }

    public Firm? Firm { get; set; }
    public Matter? Matter { get; set; }
    public Contact? ClientContact { get; set; }
    public Attachment? PdfAttachment { get; set; }
    public AppUser? CreatedByUser { get; set; }
    public ICollection<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();
}
