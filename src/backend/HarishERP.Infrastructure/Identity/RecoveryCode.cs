namespace HarishERP.Infrastructure.Identity;

public sealed class RecoveryCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime? UsedAtUtc { get; set; }
}
