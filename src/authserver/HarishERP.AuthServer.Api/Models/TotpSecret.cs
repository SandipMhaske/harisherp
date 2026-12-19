namespace HarishERP.AuthServer.Models;

public class TotpSecret
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public long LastCounter { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAt { get; set; }
}
