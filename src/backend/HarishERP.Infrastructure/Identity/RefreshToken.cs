namespace HarishERP.Infrastructure.Identity;

public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Token { get; set; } = string.Empty; // legacy plaintext rows only
    public string TokenHash { get; set; } = string.Empty;
    public Guid? FamilyId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool Revoked { get; set; }
}
