namespace LexBill.Api.Persistence.Entities;

public sealed class Firm
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? TaxId { get; set; }
    public Guid? LogoAttachmentId { get; set; }
    public string AccentColorHex { get; set; } = "#1E3A5F";
    public string CurrencyCode { get; set; } = "USD";
    public string TaxLabel { get; set; } = "Tax";
    public decimal TaxPercent { get; set; }
    public decimal TimeIncrementHours { get; set; } = 0.10m;
    public string InvoicePrefix { get; set; } = "INV-";
    public int PaymentTermsDays { get; set; } = 30;
    public string? PaymentInstructions { get; set; }
    public bool IsDemo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<AppUser> Users { get; } = [];
    public ICollection<PracticeArea> PracticeAreas { get; } = [];
    public ICollection<LeadStage> LeadStages { get; } = [];
}
