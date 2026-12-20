namespace LexBill.Api.Features.TimeEntries;

public sealed record TimeEntryDto(
    Guid Id,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid UserId,
    string? UserFullName,
    DateOnly EntryDate,
    string Description,
    decimal RawHours,
    decimal RoundedHours,
    decimal HourlyRate,
    decimal Amount,
    bool IsBillable,
    bool IsRunning,
    DateTimeOffset? TimerStartedAt,
    DateTimeOffset? TimerStoppedAt,
    Guid? InvoiceLineId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateTimeEntryRequest(
    Guid MatterId,
    Guid? UserId,
    DateOnly EntryDate,
    decimal Hours,
    string Description,
    bool IsBillable = true);

public sealed record UpdateTimeEntryRequest(
    Guid MatterId,
    DateOnly EntryDate,
    decimal Hours,
    string Description,
    bool IsBillable);

public sealed record StartTimerRequest(
    Guid MatterId,
    string? Description = null,
    bool IsBillable = true);

public sealed record StopTimerRequest(
    string? Description = null,
    bool? IsBillable = null,
    Guid? MatterId = null);
