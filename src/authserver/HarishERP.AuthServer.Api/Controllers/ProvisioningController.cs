using System.Security.Cryptography;
using System.Text;
using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.AuthServer.Controllers;

/// <summary>
/// Machine-to-machine tenant onboarding for the platform control plane.
/// Disabled unless Provisioning:SharedSecret is configured.
/// </summary>
[ApiController]
[Route("api/provisioning")]
public sealed class ProvisioningController(
    UserManager<AppUser> users, AuthDbContext db, IConfiguration config, ILogger<ProvisioningController> log)
    : ControllerBase
{
    public sealed record ProvisionOwnerRequest(
        string TenantKey, string Username, string? Email, string? Name, string? Password);

    [HttpPost("owner")]
    [AllowAnonymous]
    public async Task<IActionResult> CreateOwner([FromBody] ProvisionOwnerRequest request)
    {
        if (!SecretMatches()) return StatusCode(StatusCodes.Status403Forbidden, new { error = "Provisioning is not configured or the key is invalid." });

        var tenant = request?.TenantKey?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(tenant)) return BadRequest(new { error = "tenantKey is required." });
        if (string.IsNullOrWhiteSpace(request!.Username)) return BadRequest(new { error = "username is required." });
        if (!IsStrong(request.Password)) return BadRequest(new { error = "A password with 8+ characters, upper, lower and digit is required." });

        var normalized = users.NormalizeName(request.Username);
        if (await db.Users.AnyAsync(u => u.TenantKey == tenant && u.NormalizedUserName == normalized))
            return Conflict(new { error = "Owner already exists for this tenant.", exists = true });

        var owner = new AppUser
        {
            UserName = request.Username,
            Email = request.Email ?? request.Username,
            EmailConfirmed = true,
            Name = request.Name ?? request.Username,
            Role = "Owner",
            Active = true,
            TenantKey = tenant
        };

        var result = await users.CreateAsync(owner, request.Password!);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        await users.AddToRoleAsync(owner, "Owner");
        log.LogInformation("Provisioned owner {Username} for tenant {Tenant}", owner.UserName, tenant);

        return Created($"/api/provisioning/owner/{owner.Id}", new { id = owner.Id, username = owner.UserName, tenantKey = tenant });
    }

    private bool SecretMatches()
    {
        var configured = config["Provisioning:SharedSecret"];
        var supplied = Request.Headers["X-Provisioning-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(configured) || string.IsNullOrWhiteSpace(supplied)) return false;
        var a = Encoding.UTF8.GetBytes(configured);
        var b = Encoding.UTF8.GetBytes(supplied);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static bool IsStrong(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length >= 8
        && password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit);
}
