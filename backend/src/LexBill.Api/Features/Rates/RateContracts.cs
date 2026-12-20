namespace LexBill.Api.Features.Rates;

public sealed record UpsertRateCardRequest(
    Guid? MatterId,
    Guid? UserId,
    decimal HourlyRate,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes);

public sealed record RateCardDto(
    Guid Id,
    string Scope,
    Guid? MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid? UserId,
    string? UserDisplayName,
    decimal HourlyRate,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record EffectiveRateResponse(
    Guid RateCardId,
    decimal HourlyRate,
    string Scope,
    Guid MatterId,
    Guid UserId,
    DateOnly AsOfDate);
