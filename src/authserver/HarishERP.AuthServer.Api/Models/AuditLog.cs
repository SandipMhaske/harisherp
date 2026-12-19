namespace HarishERP.AuthServer.Models;

public class AuditLog
{
    public string? Id { get; set; }
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Resource { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public string Summary { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public long DurationMs { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
}
