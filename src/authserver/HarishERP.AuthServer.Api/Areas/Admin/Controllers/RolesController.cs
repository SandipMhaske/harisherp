using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;

namespace HarishERP.AuthServer.Areas.Admin.Controllers;

[Area("Admin")]
[Route("Admin/Roles")]
[Authorize(Policy = "AdminCookie", Roles = "Owner,Admin")]
public class RolesController : Controller
{
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<AppUser> _userManager;

    public RolesController(RoleManager<IdentityRole> roleManager, UserManager<AppUser> userManager)
    {
        _roleManager = roleManager;
        _userManager = userManager;
    }

    // Roles are global Identity rows; only platform operators (empty TenantKey) may change them.
    private async Task<string?> AdminTenantAsync()
    {
        var adminId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(adminId)) return "";
        var admin = await _userManager.FindByIdAsync(adminId);
        return string.IsNullOrWhiteSpace(admin?.TenantKey) ? null : admin!.TenantKey;
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        var adminTenant = await AdminTenantAsync();
        var roles = _roleManager.Roles.OrderBy(r => r.Name).ToList();
        var roleUserCounts = new Dictionary<string, int>();
        foreach (var role in roles)
        {
            var users = await _userManager.GetUsersInRoleAsync(role.Name!);
            roleUserCounts[role.Id] = adminTenant == null ? users.Count : users.Count(u => u.TenantKey == adminTenant);
        }
        ViewBag.RoleUserCounts = roleUserCounts;
        ViewBag.CanManage = adminTenant == null;
        return View(roles);
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create()
    {
        if (await AdminTenantAsync() != null) return Forbid();
        return View();
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string roleName)
    {
        if (await AdminTenantAsync() != null) return Forbid();
        if (string.IsNullOrWhiteSpace(roleName))
        {
            ModelState.AddModelError("", "Role name is required.");
            return View();
        }

        if (await _roleManager.RoleExistsAsync(roleName))
        {
            ModelState.AddModelError("", "Role already exists.");
            return View();
        }

        var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View();
        }

        return RedirectToAction("Index");
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string id)
    {
        if (await AdminTenantAsync() != null) return Forbid();
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        return View(role);
    }

    [HttpPost("Edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, string roleName)
    {
        if (await AdminTenantAsync() != null) return Forbid();
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        if (string.IsNullOrWhiteSpace(roleName))
        {
            ModelState.AddModelError("", "Role name is required.");
            return View(role);
        }

        if (role.Name != roleName && await _roleManager.RoleExistsAsync(roleName))
        {
            ModelState.AddModelError("", "Role already exists.");
            return View(role);
        }

        role.Name = roleName;
        var result = await _roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(role);
        }

        return RedirectToAction("Index");
    }

    [HttpGet("Details")]
    public async Task<IActionResult> Details(string id)
    {
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        var adminTenant = await AdminTenantAsync();
        var users = await _userManager.GetUsersInRoleAsync(role.Name!);
        if (adminTenant != null) users = users.Where(u => u.TenantKey == adminTenant).ToList();
        ViewBag.Users = users;
        ViewBag.CanManage = adminTenant == null;
        return View(role);
    }

    [HttpPost("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        if (await AdminTenantAsync() != null) return Forbid();
        var role = await _roleManager.FindByIdAsync(id);
        if (role == null) return NotFound();

        await _roleManager.DeleteAsync(role);
        return RedirectToAction("Index");
    }
}
