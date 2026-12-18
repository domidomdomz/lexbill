using System.Security.Claims;

namespace LexBill.Api.Common.Tenancy;

public sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public const string FirmIdClaim = "firm_id";
    public const string IsDemoClaim = "is_demo";

    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public Guid? FirmId
    {
        get
        {
            var raw = User?.FindFirstValue(FirmIdClaim);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public Guid? UserId
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Role => User?.FindFirstValue(ClaimTypes.Role) ?? User?.FindFirstValue("role");

    public bool IsDemo =>
        bool.TryParse(User?.FindFirstValue(IsDemoClaim), out var isDemo) && isDemo;

    public Guid RequireFirmId() =>
        FirmId ?? throw new InvalidOperationException("No tenant context is available for the current request.");

    public Guid RequireUserId() =>
        UserId ?? throw new InvalidOperationException("No user context is available for the current request.");
}
