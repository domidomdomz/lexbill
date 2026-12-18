namespace LexBill.Api.Common.Tenancy;

public interface ITenantContext
{
    Guid? FirmId { get; }
    Guid? UserId { get; }
    string? Role { get; }
    bool IsDemo { get; }
    Guid RequireFirmId();
    Guid RequireUserId();
}
