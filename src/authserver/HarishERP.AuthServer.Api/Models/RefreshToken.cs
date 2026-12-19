using System.ComponentModel.DataAnnotations.Schema;

namespace HarishERP.AuthServer.Models;

public class RefreshToken
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    // Legacy plaintext rows only. New rows keep this empty and store TokenHash.
    public string Token { get; set; } = string.Empty;
    public string? TokenHash { get; set; }
    public Guid? FamilyId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool Revoked { get; set; }
    public string? RevokedAt { get; set; }
    public string? RevokedBy { get; set; }
    public string? ReplacedByToken { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // The raw token is returned to the caller once and never persisted.
    [NotMapped]
    public string RawToken { get; set; } = string.Empty;
}
