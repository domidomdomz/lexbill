namespace LexBill.Api.Features.Contacts;

public sealed record UpsertContactRequest(
    string Type,
    string? FirstName,
    string? LastName,
    string? OrganizationName,
    string? Email,
    string? Phone,
    string? Address,
    string? Notes);

public sealed record ContactDto(
    Guid Id,
    string Type,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? OrganizationName,
    string? Email,
    string? Phone,
    string? Address,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record PagedContactsResponse(
    IReadOnlyList<ContactDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
