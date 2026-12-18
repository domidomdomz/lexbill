using Microsoft.AspNetCore.Identity;

namespace LexBill.Api.Persistence.Entities;

public sealed class AppUser : IdentityUser<Guid>
{
    public Guid FirmId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    public Firm? Firm { get; set; }
}
