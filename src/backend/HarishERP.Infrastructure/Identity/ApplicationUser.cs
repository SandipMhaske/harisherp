using Microsoft.AspNetCore.Identity;

namespace HarishERP.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public Guid? EmployeeId { get; set; }
    public string Role { get; set; } = "Staff";
    public bool TotpEnabled { get; set; }
    public string? TotpSecret { get; set; }
    public long TotpLastCounter { get; set; }
}