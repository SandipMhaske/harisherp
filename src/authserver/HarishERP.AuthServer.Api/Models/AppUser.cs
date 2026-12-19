using Microsoft.AspNetCore.Identity;

namespace HarishERP.AuthServer.Models;

public class AppUser : IdentityUser
{
    public string Name { get; set; } = string.Empty;
    public string? EmployeeId { get; set; }
    public string? BranchId { get; set; } // server-issued `branch_id`; no client spoof
    // Empty on single-tenant installs; set from the login tenant on shared SaaS auth.
    public string TenantKey { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Role { get; set; } = "Staff";
}
