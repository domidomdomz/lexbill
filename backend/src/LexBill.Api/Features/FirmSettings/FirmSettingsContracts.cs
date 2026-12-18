namespace LexBill.Api.Features.FirmSettings;

public sealed record FirmSettingsResponse(
    Guid Id,
    string Name,
    string? Address,
    string? TaxId,
    Guid? LogoAttachmentId,
    string AccentColorHex,
    string CurrencyCode,
    string TaxLabel,
    decimal TaxPercent,
    decimal TimeIncrementHours,
    string InvoicePrefix,
    int PaymentTermsDays,
    string? PaymentInstructions,
    bool IsDemo,
    DateTimeOffset UpdatedAt);

public sealed record UpdateFirmSettingsRequest(
    string Name,
    string? Address,
    string? TaxId,
    string AccentColorHex,
    string CurrencyCode,
    string TaxLabel,
    decimal TaxPercent,
    decimal TimeIncrementHours,
    string InvoicePrefix,
    int PaymentTermsDays,
    string? PaymentInstructions);

public sealed record PracticeAreaDto(
    Guid Id,
    string Name,
    bool IsActive,
    int SortOrder);

public sealed record UpsertPracticeAreaRequest(
    string Name,
    bool IsActive,
    int SortOrder);

public sealed record LeadStageDto(
    Guid Id,
    string Name,
    int SortOrder,
    bool IsWon,
    bool IsLost);

public sealed record UpsertLeadStageRequest(
    string Name,
    int SortOrder,
    bool IsWon,
    bool IsLost);

public sealed record FirmUserDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record CreateFirmUserRequest(
    string FullName,
    string Email,
    string Password,
    string Role);

public sealed record UpdateFirmUserRequest(
    string? Role,
    bool? IsActive,
    string? FullName = null);
