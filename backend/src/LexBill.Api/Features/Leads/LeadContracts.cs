namespace LexBill.Api.Features.Leads;

public sealed record UpsertLeadRequest(
    string Title,
    Guid LeadStageId,
    Guid? ContactId,
    Guid? AssignedAttorneyId,
    decimal? EstimatedValue,
    string? Source,
    string? Description);

public sealed record MoveLeadStageRequest(Guid LeadStageId);

public sealed record CreateActivityNoteRequest(string Body);

public sealed record ActivityNoteDto(
    Guid Id,
    Guid LeadId,
    Guid AuthorUserId,
    string AuthorName,
    string Body,
    DateTimeOffset CreatedAt);

public sealed record LeadDto(
    Guid Id,
    string Title,
    Guid LeadStageId,
    string LeadStageName,
    bool IsWonStage,
    bool IsLostStage,
    Guid? ContactId,
    string? ContactName,
    Guid? AssignedAttorneyId,
    string? AssignedAttorneyName,
    decimal? EstimatedValue,
    string? Source,
    string? Description,
    int NoteCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record LeadDetailDto(
    Guid Id,
    string Title,
    Guid LeadStageId,
    string LeadStageName,
    bool IsWonStage,
    bool IsLostStage,
    Guid? ContactId,
    string? ContactName,
    Guid? AssignedAttorneyId,
    string? AssignedAttorneyName,
    decimal? EstimatedValue,
    string? Source,
    string? Description,
    IReadOnlyList<ActivityNoteDto> Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record PagedLeadsResponse(
    IReadOnlyList<LeadDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
