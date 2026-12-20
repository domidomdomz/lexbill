namespace LexBill.Api.Features.Audit;

public sealed record AuditEntryDto(
    Guid Id,
    Guid? ActorUserId,
    string? ActorName,
    string? ActorEmail,
    string? ActorRole,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? MetadataJson,
    DateTimeOffset OccurredAt);

public sealed record PagedAuditEntriesResponse(
    IReadOnlyList<AuditEntryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
