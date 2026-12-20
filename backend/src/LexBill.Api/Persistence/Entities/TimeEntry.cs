using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Persistence.Entities;

public sealed class TimeEntry : ITenantOwned
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid MatterId { get; set; }
    public Guid UserId { get; set; }
    public DateOnly EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal RawHours { get; set; }
    public decimal RoundedHours { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal Amount { get; set; }
    public bool IsBillable { get; set; } = true;
    public DateTimeOffset? TimerStartedAt { get; set; }
    public DateTimeOffset? TimerStoppedAt { get; set; }
    public Guid? InvoiceLineId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsRunning => TimerStartedAt.HasValue && !TimerStoppedAt.HasValue;

    public Firm? Firm { get; set; }
    public Matter? Matter { get; set; }
    public AppUser? User { get; set; }
}
