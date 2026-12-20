namespace LexBill.Api.Features.Conflicts;

public sealed record ConflictMatchDto(
    string Source,
    Guid EntityId,
    string DisplayName,
    string? ContactType,
    string? Email,
    Guid? MatterId,
    string? MatterCode,
    string? MatterTitle,
    string? PartyRole,
    bool IsOpposingParty,
    double SimilarityScore);

public sealed record ConflictSearchResponse(
    string Query,
    bool HasPotentialConflict,
    int TotalMatches,
    int OpposingPartyMatchCount,
    IReadOnlyList<ConflictMatchDto> Matches);
