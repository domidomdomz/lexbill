namespace LexBill.Api.Persistence.Entities;

public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid FirmId { get; set; }
    public Guid UserId { get; set; }
    public Guid TokenFamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }

    public Firm? Firm { get; set; }
    public AppUser? User { get; set; }
}
