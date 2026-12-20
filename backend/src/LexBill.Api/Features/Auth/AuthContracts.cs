namespace LexBill.Api.Features.Auth;

public sealed record RegisterFirmRequest(
    string FirmName,
    string FullName,
    string Email,
    string Password);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record DemoLoginRequest(string Role);

public sealed record FirmSummaryDto(
    Guid Id,
    string Name,
    string AccentColorHex,
    string CurrencyCode,
    decimal TimeIncrementHours,
    bool IsDemo);

public sealed record AuthUserResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    FirmSummaryDto Firm);
