using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace HarishERP.AuthServer.Controllers;

public partial class AuthController
{
    // ================================================================
    // PERSONAL DATA (GDPR Compliance)
    // ================================================================

    /// <summary>
    /// Download all personal data for the current user as JSON.
    /// </summary>
    [HttpGet("personal-data")]
    public async Task<IActionResult> DownloadPersonalData()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        _logger.LogInformation("User with ID '{UserId}' requested their personal data.", userId);

        // Collect personal data from AppUser
        var personalData = new Dictionary<string, string?>();
        var props = typeof(AppUser).GetProperties()
            .Where(p => p.Name != "PasswordHash" && p.Name != "SecurityStamp" && p.Name != "ConcurrencyStamp");

        foreach (var prop in props)
        {
            personalData[prop.Name] = prop.GetValue(user)?.ToString() ?? "null";
        }

        // Add refresh tokens info (without the actual token)
        var tokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId)
            .Select(t => new { t.Id, t.ExpiresAt, t.Revoked, t.CreatedAt })
            .ToListAsync();

        personalData["RefreshTokenCount"] = tokens.Count.ToString();
        personalData["ActiveSessions"] = tokens.Count(t => !t.Revoked).ToString();

        var json = JsonSerializer.Serialize(personalData, new JsonSerializerOptions { WriteIndented = true });
        var bytes = Encoding.UTF8.GetBytes(json);

        return File(bytes, "application/json", "PersonalData.json");
    }

    /// <summary>
    /// Delete the current user's account and all associated data.
    /// Requires password confirmation.
    /// </summary>
    [HttpDelete("personal-data")]
    public async Task<IActionResult> DeletePersonalData([FromBody] DeletePersonalDataRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        // Require password confirmation if user has a password
        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (hasPassword)
        {
            if (string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { error = "Password is required to delete account" });

            if (!await _userManager.CheckPasswordAsync(user, request.Password))
                return BadRequest(new { error = "Password not correct" });
        }

        // Revoke all refresh tokens
        var tokens = await _db.RefreshTokens.Where(t => t.UserId == userId).ToListAsync();
        foreach (var t in tokens)
        {
            t.Revoked = true;
            t.RevokedAt = DateTime.UtcNow.ToString("o");
            t.RevokedBy = "account-deletion";
        }
        await _db.SaveChangesAsync();

        // Delete user
        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { error = "Failed to delete account", details = result.Errors.Select(e => e.Description) });

        _logger.LogInformation("User with ID '{UserId}' deleted their account.", userId);

        // Sign out
        await HttpContext.SignOutAsync("AdminCookie");

        return Ok(new { success = true, message = "Account deleted successfully" });
    }
}

public class DeletePersonalDataRequest
{
    public string Password { get; set; } = string.Empty;
}