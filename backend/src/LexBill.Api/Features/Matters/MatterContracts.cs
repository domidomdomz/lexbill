namespace LexBill.Api.Features.Matters;

public sealed record UpsertMatterRequest(
    string Title,
    string? Description,
    Guid ClientContactId,
    Guid? ResponsibleAttorneyId,
    Guid? PracticeAreaId,
    string? Status,
    string BillingArrangement,
    decimal? FlatFeeAmount,
    decimal? RetainerTarget,
    DateOnly? OpenedDate,
    DateOnly? ClosedDate);

public sealed record UpsertMatterPartyRequest(
    Guid? ContactId,
    string Name,
    string Role,
    string? Notes);

public sealed record ConvertLeadToMatterRequest(
    string? Title,
    string? Description,
    Guid? ClientContactId,
    Guid? ResponsibleAttorneyId,
    Guid? PracticeAreaId,
    string? BillingArrangement,
    decimal? FlatFeeAmount,
    decimal? RetainerTarget,
    DateOnly? OpenedDate);

public sealed record MatterPartyDto(
    Guid Id,
    Guid MatterId,
    Guid? ContactId,
    string? ContactName,
    string Name,
    string Role,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record MatterDto(
    Guid Id,
    string Code,
    string Title,
    string? Description,
    Guid ClientContactId,
    string ClientContactName,
    Guid? ResponsibleAttorneyId,
    string? ResponsibleAttorneyName,
    Guid? PracticeAreaId,
    string? PracticeAreaName,
    string Status,
    string BillingArrangement,
    decimal? FlatFeeAmount,
    decimal? RetainerTarget,
    DateOnly OpenedDate,
    DateOnly? ClosedDate,
    int PartyCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record MatterDetailDto(
    Guid Id,
    string Code,
    string Title,
    string? Description,
    Guid ClientContactId,
    string ClientContactName,
    Guid? ResponsibleAttorneyId,
    string? ResponsibleAttorneyName,
    Guid? PracticeAreaId,
    string? PracticeAreaName,
    string Status,
    string BillingArrangement,
    decimal? FlatFeeAmount,
    decimal? RetainerTarget,
    DateOnly OpenedDate,
    DateOnly? ClosedDate,
    IReadOnlyList<MatterPartyDto> Parties,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record PagedMattersResponse(
    IReadOnlyList<MatterDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
