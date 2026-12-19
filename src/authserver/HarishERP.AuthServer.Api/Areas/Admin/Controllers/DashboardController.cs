using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;

namespace HarishERP.AuthServer.Areas.Admin.Controllers;

[Area("Admin")]
[Route("Admin/Dashboard")]
[Authorize(Policy = "AdminCookie")]
public class DashboardController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly AuthDbContext _db;

    public DashboardController(UserManager<AppUser> userManager, RoleManager<IdentityRole> roleManager, AuthDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _db = db;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        // Tenant owners/admins see their own tenant's counts, never the shared auth database totals.
        var adminId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        var admin = string.IsNullOrWhiteSpace(adminId) ? null : await _userManager.FindByIdAsync(adminId);
        var tenant = string.IsNullOrWhiteSpace(admin?.TenantKey) ? null : admin!.TenantKey;
        var usersQuery = _userManager.Users.AsQueryable();
        if (tenant != null) usersQuery = usersQuery.Where(u => u.TenantKey == tenant);
        var users = await usersQuery.OrderByDescending(u => u.CreatedAt).ToListAsync();

        ViewBag.TotalUsers = users.Count;
        ViewBag.ActiveUsers = users.Count(u => u.Active);
        ViewBag.TenantUsers = users.Count(u => u.TenantKey != "");
        ViewBag.RecentUsers = users.Take(8).ToList();
        if (tenant == null)
        {
            ViewBag.TotalRoles = await _roleManager.Roles.CountAsync();
            ViewBag.ActiveSessions = await _db.RefreshTokens.CountAsync(t => !t.Revoked && t.ExpiresAt > DateTime.UtcNow);
        }
        else
        {
            var roleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var user in users)
                foreach (var role in await _userManager.GetRolesAsync(user)) roleNames.Add(role);
            ViewBag.TotalRoles = roleNames.Count;
            var ids = users.Select(u => u.Id).ToList();
            ViewBag.ActiveSessions = await _db.RefreshTokens.CountAsync(t => ids.Contains(t.UserId) && !t.Revoked && t.ExpiresAt > DateTime.UtcNow);
        }
        return View();
    }
}