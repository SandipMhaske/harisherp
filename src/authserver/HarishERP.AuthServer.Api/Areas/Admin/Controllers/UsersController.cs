using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;
using HarishERP.AuthServer.Authorization;

namespace HarishERP.AuthServer.Areas.Admin.Controllers;

[Area("Admin")]
[Route("Admin/Users")]
[Authorize(Policy = "AdminCookie", Roles = "Owner,Admin")]
public class UsersController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UsersController(UserManager<AppUser> userManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    // Platform operators (empty TenantKey) manage every tenant; tenant owners/admins stay in their own tenant.
    private async Task<string?> AdminTenantAsync()
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(adminId)) return "";
        var admin = await _userManager.FindByIdAsync(adminId);
        return string.IsNullOrWhiteSpace(admin?.TenantKey) ? null : admin!.TenantKey;
    }

    private async Task<AppUser?> FindManageableAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return null;
        var tenant = await AdminTenantAsync();
        return tenant == null || user.TenantKey == tenant ? user : null;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index(string? tenant = null, string? q = null)
    {
        var adminTenant = await AdminTenantAsync();
        var query = _userManager.Users.AsQueryable();
        if (adminTenant != null) query = query.Where(u => u.TenantKey == adminTenant);
        else if (!string.IsNullOrWhiteSpace(tenant)) query = query.Where(u => u.TenantKey == tenant.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => (u.UserName ?? "").Contains(term) || (u.Email ?? "").Contains(term) || (u.Name ?? "").Contains(term));
        }
        var users = query.OrderBy(u => u.TenantKey).ThenBy(u => u.UserName).ToList();
        var userRoles = new Dictionary<string, IList<string>>();
        foreach (var user in users) userRoles[user.Id] = await _userManager.GetRolesAsync(user);
        ViewBag.UserRoles = userRoles;
        ViewBag.Tenant = adminTenant ?? tenant ?? "";
        ViewBag.Q = q ?? "";
        ViewBag.Tenants = adminTenant != null
            ? new List<string> { adminTenant }
            : _userManager.Users.Select(u => u.TenantKey).Distinct().OrderBy(x => x).ToList();
        return View(users);
    }

    [HttpGet("Details/{id}")]
    public async Task<IActionResult> Details(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        ViewBag.Roles = await _userManager.GetRolesAsync(user);
        ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
        ViewBag.Claims = await _userManager.GetClaimsAsync(user);
        return View(user);
    }

    [HttpGet("Create")]
    public IActionResult Create()
    {
        ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
        return View();
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string username, string? email, string password, string name, string role, string? tenantKey)
    {
        username = (username ?? "").Trim();
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        tenantKey = (tenantKey ?? "").Trim().ToLowerInvariant();
        var adminTenant = await AdminTenantAsync();
        if (adminTenant != null) tenantKey = adminTenant;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError("", "Username and password are required.");
            ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
            return View();
        }

        var user = new AppUser
        {
            UserName = username,
            Email = email,
            Name = string.IsNullOrWhiteSpace(name) ? username : name.Trim(),
            Role = AuthPermissions.Canonical(string.IsNullOrWhiteSpace(role) ? "Staff" : role),
            TenantKey = tenantKey,
            Active = true,
            EmailConfirmed = !string.IsNullOrWhiteSpace(email)
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
            return View();
        }

        var roleResult = await _userManager.AddToRoleAsync(user, user.Role);
        if (!roleResult.Succeeded)
        {
            foreach (var error in roleResult.Errors) ModelState.AddModelError("", error.Description);
            ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
            return View();
        }
        await _userManager.UpdateAsync(user);
        TempData["Success"] = $"User '{user.UserName}' created.";
        return RedirectToAction("Index");
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
        ViewBag.UserRoles = await _userManager.GetRolesAsync(user);
        return View(user);
    }

    [HttpPost("Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, string username, string? email, string name, string role, bool active, string? tenantKey)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        var adminTenant = await AdminTenantAsync();
        user.Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        user.UserName = (username ?? "").Trim();
        user.Name = string.IsNullOrWhiteSpace(name) ? user.UserName : name.Trim();
        user.Role = AuthPermissions.Canonical(string.IsNullOrWhiteSpace(role) ? "Staff" : role);
        user.Active = active;
        user.TenantKey = adminTenant ?? (tenantKey ?? "").Trim().ToLowerInvariant();

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var error in updateResult.Errors)
                ModelState.AddModelError("", error.Description);
            ViewBag.AllRoles = _roleManager.Roles.Select(r => r.Name).ToList();
            ViewBag.UserRoles = await _userManager.GetRolesAsync(user);
            return View(user);
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Any())
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, user.Role);
        await _userManager.UpdateAsync(user);
        TempData["Success"] = "User updated.";
        return RedirectToAction("Index");
    }

    [HttpPost("ToggleActive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        user.Active = !user.Active;
        await _userManager.UpdateAsync(user);
        return RedirectToAction("Index");
    }

    [HttpPost("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        await _userManager.DeleteAsync(user);
        return RedirectToAction("Index");
    }

    [HttpGet("ManageRoles")]
    public async Task<IActionResult> ManageRoles(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        var userRoles = await _userManager.GetRolesAsync(user);
        var allRoles = _roleManager.Roles.Select(r => r.Name!).ToList();

        ViewBag.User = user;
        ViewBag.UserRoles = userRoles;
        ViewBag.AllRoles = allRoles;
        return View();
    }

    [HttpPost("ManageRoles")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManageRoles(string id, string[] selectedRoles)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        var currentRoles = await _userManager.GetRolesAsync(user);
        var rolesToRemove = currentRoles.Except(selectedRoles ?? Array.Empty<string>()).ToList();
        var rolesToAdd = (selectedRoles ?? Array.Empty<string>()).Except(currentRoles).ToList();

        if (rolesToRemove.Any())
            await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
        if (rolesToAdd.Any())
            await _userManager.AddToRolesAsync(user, rolesToAdd);

        user.Role = AuthPermissions.Canonical((selectedRoles ?? Array.Empty<string>()).FirstOrDefault() ?? "Staff");
        await _userManager.UpdateAsync(user);

        return RedirectToAction("Details", new { id });
    }

    [HttpGet("ResetPassword")]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        ViewBag.User = user;
        return View();
    }

    [HttpPost("ResetPassword")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, string newPassword, string confirmPassword)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        {
            ModelState.AddModelError("", "Passwords do not match or are empty.");
            ViewBag.User = user;
            return View();
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            ViewBag.User = user;
            return View();
        }

        return RedirectToAction("Details", new { id });
    }

    [HttpGet("ManageClaims")]
    public async Task<IActionResult> ManageClaims(string id)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        var claims = await _userManager.GetClaimsAsync(user);
        ViewBag.User = user;
        ViewBag.Claims = claims;
        return View();
    }

    [HttpPost("ManageClaims")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManageClaims(string id, string claimType, string claimValue)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(claimType) && !string.IsNullOrWhiteSpace(claimValue))
        {
            await _userManager.AddClaimAsync(user, new System.Security.Claims.Claim(claimType, claimValue));
        }

        return RedirectToAction("ManageClaims", new { id });
    }

    [HttpPost("RemoveClaim")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveClaim(string id, string claimType, string claimValue)
    {
        var user = await FindManageableAsync(id);
        if (user == null) return NotFound();

        await _userManager.RemoveClaimAsync(user, new System.Security.Claims.Claim(claimType, claimValue));
        return RedirectToAction("ManageClaims", new { id });
    }
}
