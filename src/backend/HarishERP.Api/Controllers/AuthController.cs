using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IConfiguration _config;
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IWebHostEnvironment _env;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration config,
        Infrastructure.Persistence.AppDbContext db,
        ITenantContext tenant,
        IWebHostEnvironment env)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _config = config;
        _db = db;
        _tenant = tenant;
        _env = env;
    }

    [HttpGet("status")]
    [AllowAnonymous]
    public async Task<IActionResult> Status()
    {
        var users = _userManager.Users.ToList();
        var needsSetup = users.Count == 0;
        var user = User.Identity?.IsAuthenticated == true ? await _userManager.GetUserAsync(User) : null;
        return Ok(new
        {
            needsSetup,
            authenticated = User.Identity?.IsAuthenticated == true,
            user = user is null ? null : new { username = user.UserName, name = user.DisplayName, role = user.Role },
            accountCount = users.Count
        });
    }

    [HttpPost("setup")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Setup([FromBody] SetupRequest req)
    {
        // AuthServer owns production identities. Keep the tenant compatibility store
        // available only where tests and local development expect it.
        if (!_env.IsDevelopment() && !_env.IsEnvironment("Test"))
            return NotFound();

        if (_userManager.Users.Any())
            return BadRequest(new { error = "Already configured" });

        await EnsureRolesAsync();

        var user = new ApplicationUser
        {
            UserName = req.Username,
            Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(),
            DisplayName = req.Name ?? req.Username,
            Role = "Owner"
        };
        var result = await _userManager.CreateAsync(user, req.Password);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

        await _userManager.AddToRoleAsync(user, "Owner");
        var (access, refresh) = await IssueTokensAsync(user);
        return Ok(new { accessToken = access, refreshToken = refresh, user = new { username = user.UserName, name = user.DisplayName, role = user.Role } });
    }

        [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var user = await _userManager.FindByNameAsync(req.Username);
        if (user is null)
        {
            await AuditLoginFailedAsync(req.Username);
            return Unauthorized(new { error = "Invalid credentials" });
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            await AuditLoginFailedAsync(user);
            return Unauthorized(new { error = "Invalid credentials" });
        }

        if (user.TotpEnabled)
        {
            if (string.IsNullOrWhiteSpace(req.Code))
                return Ok(new { twoFactorRequired = true });
            if (!await AcceptTotpAsync(user, req.Code) && !await UseRecoveryCodeAsync(user, req.Code))
            {
                await AuditLoginFailedAsync(user);
                return Unauthorized(new { error = "Invalid code", twoFactorRequired = true });
            }
        }

        Audit("auth.login", user, user.Id, 200);
        var (access, refresh) = await IssueTokensAsync(user);
        return Ok(new { accessToken = access, refreshToken = refresh, user = new { username = user.UserName, name = user.DisplayName, role = user.Role } });
    }

        [AllowAnonymous]
    [HttpPost("refresh")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest req)
    {
        if (string.IsNullOrEmpty(req.RefreshToken)) return Unauthorized(new { error = "Invalid refresh token" });
        var hash = HashToken(req.RefreshToken);
        var stored = _db.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash || t.Token == req.RefreshToken);
        if (stored is null || stored.ExpiresAtUtc < DateTime.UtcNow)
            return Unauthorized(new { error = "Invalid refresh token" });

        var user = await _userManager.FindByIdAsync(stored.UserId);
        if (user is null) return Unauthorized();

        if (stored.Revoked)
        {
            // A revoked token presented again is a replay: revoke its whole rotation chain.
            var chain = stored.FamilyId is { } family
                ? _db.RefreshTokens.Where(t => t.FamilyId == family).ToList()
                : new List<RefreshToken> { stored };
            foreach (var token in chain) token.Revoked = true;
            Audit("auth.refresh.reuse", user, stored.Id.ToString(), 401);
            await _db.SaveChangesAsync();
            return Unauthorized(new { error = "Invalid refresh token" });
        }

        stored.Revoked = true;
        stored.Token = string.Empty;
        Audit("auth.refresh", user, stored.Id.ToString(), 200);
        await _db.SaveChangesAsync();

        var (access, refresh) = await IssueTokensAsync(user, stored.FamilyId);
        return Ok(new { accessToken = access, refreshToken = refresh });
    }

        [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest req)
    {
        if (string.IsNullOrEmpty(req.RefreshToken)) return Ok(new { success = true });
        var hash = HashToken(req.RefreshToken);
        var stored = _db.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash);
        if (stored is not null) { stored.Revoked = true; await _db.SaveChangesAsync(); }
        return Ok(new { success = true });
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        await RevokeRefreshTokensAsync(user);
        await AuditAsync("auth.logout-all", user);
        return Ok(new { success = true });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        return Ok(new { username = user.UserName, name = user.DisplayName, role = user.Role });
    }

        [AllowAnonymous]
    [HttpGet("roles")]
    public IActionResult Roles() => Ok(Permissions.Roles);

    [HttpGet("accounts")]
    [RequirePermission("staff.edit")]
    public IActionResult Accounts() =>
        Ok(_userManager.Users.Select(u => new
        {
            username = u.UserName, name = u.DisplayName, role = u.Role, employeeId = u.EmployeeId
        }).ToList());

    [HttpPost("accounts")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateAccountRequest req)
    {
        if (await _userManager.FindByNameAsync(req.Username) is not null)
            return Conflict(new { error = "User exists" });

        var requestedRole = req.Role ?? "Staff";
        if (!Permissions.Roles.Contains(requestedRole, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { error = "Unknown role" });
        var role = Permissions.Canonical(requestedRole);
        if (req.EmployeeId is { } employeeId && !await _db.Employees.AnyAsync(e => e.Id == employeeId))
            return BadRequest(new { error = "Unknown employee" });
        await EnsureRolesAsync();
        var user = new ApplicationUser
        {
            UserName = req.Username, Email = req.Email, DisplayName = req.Name ?? req.Username,
            Role = role, EmployeeId = req.EmployeeId
        };
        var result = await _userManager.CreateAsync(user, req.Password);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(e => e.Description) });
        await _userManager.AddToRoleAsync(user, user.Role);
        return Ok(new { username = user.UserName, name = user.DisplayName, role = user.Role });
    }

    [HttpPut("accounts/{username}/role")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> SetRole(string username, [FromBody] SetRoleRequest req)
    {
        var user = await _userManager.FindByNameAsync(username);
        if (user is null) return NotFound();
        if (!Permissions.Roles.Contains(req.Role, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { error = "Unknown role" });
        await EnsureRolesAsync();
        var oldRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, oldRoles);
        user.Role = Permissions.Canonical(req.Role);
        await _userManager.UpdateAsync(user);
        await _userManager.AddToRoleAsync(user, user.Role);
        return Ok(new { username = user.UserName, role = user.Role });
    }

    [HttpPut("accounts/{username}/employee")]
    [RequirePermission("staff.edit")]
    public async Task<IActionResult> SetEmployee(string username, [FromBody] SetEmployeeRequest req)
    {
        var user = await _userManager.FindByNameAsync(username);
        if (user is null) return NotFound();
        if (req.EmployeeId is { } employeeId && !await _db.Employees.AnyAsync(e => e.Id == employeeId))
            return BadRequest(new { error = "Unknown employee" });
        user.EmployeeId = req.EmployeeId;
        await _userManager.UpdateAsync(user);
        return Ok(new { username = user.UserName, employeeId = user.EmployeeId });
    }

    [HttpDelete("accounts/{username}")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> DeleteAccount(string username)
    {
        var user = await _userManager.FindByNameAsync(username);
        if (user is null) return NotFound();
        await _userManager.DeleteAsync(user);
        return Ok(new { success = true });
    }

        [HttpGet("password-info")]
    [Authorize]
    public IActionResult PasswordInfo() => Ok(new { minLength = 8, requireDigit = true });

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var result = await _userManager.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(e => e.Description) });
        await RevokeRefreshTokensAsync(user);
        await AuditAsync("auth.password.change", user);
        return Ok(new { success = true });
    }

    [HttpGet("audit")]
    [RequirePermission("audit.view")]
    public IActionResult Audit([FromQuery] int days = 30)
    {
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));
        return Ok(ScopedAuditLogs().Where(a => a.CreatedAtUtc >= since).OrderByDescending(a => a.CreatedAtUtc).Take(200).ToList());
    }

    [HttpGet("audit/stats")]
    [RequirePermission("audit.view")]
    public IActionResult AuditStats([FromQuery] int days = 30)
    {
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));
        return Ok(new { count = ScopedAuditLogs().Count(a => a.CreatedAtUtc >= since) });
    }

    private IQueryable<AuditLog> ScopedAuditLogs()
    {
        var tenantKey = _tenant.TenantKey;
        var shared = _tenant.SharedDatabase;
        return _db.AuditLogs.Where(a => shared
            ? a.TenantKey == tenantKey
            : tenantKey == null || a.TenantKey == null || a.TenantKey == tenantKey);
    }

    [HttpPost("2fa/setup")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> TotpSetup([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] TotpSetupRequest? req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (user.TotpEnabled)
        {
            if (!await AcceptTotpAsync(user, req?.Code))
                return BadRequest(new { error = "Invalid code" });
            await RevokeRefreshTokensAsync(user);
        }
        var secret = TotpHelper.GenerateSecret(20);
        user.TotpSecret = secret;
        user.TotpEnabled = false;
        user.TotpLastCounter = 0;
        await _userManager.UpdateAsync(user);
        var recoveryCodes = await ReplaceRecoveryCodesAsync(user);
        await AuditAsync("auth.totp.setup", user);
        var uri = $"otpauth://totp/HarishERP:{user.UserName}?secret={secret}&issuer=HarishERP";
        return Ok(new { secret, uri, recoveryCodes });
    }

    [HttpPost("2fa/recovery-codes")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> RegenerateRecoveryCodes([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] TotpSetupRequest? req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (user.TotpEnabled && !await AcceptTotpAsync(user, req?.Code))
            return BadRequest(new { error = "Invalid code" });
        await RevokeRefreshTokensAsync(user);
        var recoveryCodes = await ReplaceRecoveryCodesAsync(user);
        await AuditAsync("auth.recovery-code.regenerate", user);
        return Ok(new { recoveryCodes });
    }

    [HttpPost("2fa/verify")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> TotpVerify([FromBody] TotpVerifyRequest req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || string.IsNullOrEmpty(user.TotpSecret)) return BadRequest(new { error = "No secret" });
        if (!await AcceptTotpAsync(user, req.Code, u => u.TotpEnabled = true))
            return BadRequest(new { error = "Invalid code" });
        await RevokeRefreshTokensAsync(user);
        await AuditAsync("auth.totp.enable", user);
        return Ok(new { success = true });
    }

    [HttpPost("2fa/disable")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> TotpDisable([FromBody] TotpVerifyRequest req)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (user.TotpEnabled && !await AcceptTotpAsync(user, req.Code, u =>
            {
                u.TotpEnabled = false;
                u.TotpSecret = null;
            }))
            return BadRequest(new { error = "Invalid code" });
        _db.RecoveryCodes.RemoveRange(_db.RecoveryCodes.Where(c => c.UserId == user.Id));
        await RevokeRefreshTokensAsync(user);
        await AuditAsync("auth.totp.disable", user);
        return Ok(new { success = true });
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var role in Permissions.Roles)
            if (!await _roleManager.RoleExistsAsync(role))
                await _roleManager.CreateAsync(new IdentityRole(role));
    }

    private async Task<bool> AcceptTotpAsync(ApplicationUser user, string? code, Action<ApplicationUser>? onSuccess = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrEmpty(user.TotpSecret)) return false;
        if (!TotpHelper.TryVerify(user.TotpSecret, code, 1, out var counter) || counter <= user.TotpLastCounter)
            return false;
        user.TotpLastCounter = counter;
        onSuccess?.Invoke(user);
        return (await _userManager.UpdateAsync(user)).Succeeded;
    }

    private async Task<List<string>> ReplaceRecoveryCodesAsync(ApplicationUser user)
    {
        _db.RecoveryCodes.RemoveRange(_db.RecoveryCodes.Where(c => c.UserId == user.Id));
        var codes = new List<string>();
        for (var i = 0; i < 10; i++)
        {
            var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(5));
            var code = raw[..5] + "-" + raw[5..];
            codes.Add(code);
            _db.RecoveryCodes.Add(new RecoveryCode { UserId = user.Id, CodeHash = HashToken(code) });
        }
        await _db.SaveChangesAsync();
        return codes;
    }

    private async Task<bool> UseRecoveryCodeAsync(ApplicationUser user, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        var hash = HashToken(code.Trim().ToUpperInvariant());
        var row = await _db.RecoveryCodes.FirstOrDefaultAsync(c =>
            c.UserId == user.Id && c.CodeHash == hash && c.UsedAtUtc == null);
        if (row is null) return false;
        row.UsedAtUtc = DateTime.UtcNow;
        Audit("auth.recovery-code.use", user, user.Id, 200);
        await _db.SaveChangesAsync();
        await RevokeRefreshTokensAsync(user);
        return true;
    }

    private async Task RevokeRefreshTokensAsync(ApplicationUser user)
    {
        var tokens = _db.RefreshTokens.Where(t => t.UserId == user.Id && !t.Revoked).ToList();
        if (tokens.Count == 0) return;
        foreach (var token in tokens) token.Revoked = true;
        await _db.SaveChangesAsync();
    }

    private void Audit(string action, ApplicationUser user, string entityId, int statusCode) =>
        _db.AuditLogs.Add(new AuditLog
        {
            TenantKey = _tenant.TenantKey,
            UserId = user.Id,
            UserName = user.UserName,
            Role = user.Role,
            Action = action,
            Resource = "auth",
            EntityId = entityId,
            StatusCode = statusCode
        });

    private async Task AuditAsync(string action, ApplicationUser user)
    {
        Audit(action, user, user.Id, 200);
        await _db.SaveChangesAsync();
    }

    private async Task AuditLoginFailedAsync(ApplicationUser user)
    {
        Audit("auth.login.failed", user, user.Id, 401);
        await _db.SaveChangesAsync();
    }

    private async Task AuditLoginFailedAsync(string? userName)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            TenantKey = _tenant.TenantKey,
            UserName = userName,
            Action = "auth.login.failed",
            Resource = "auth",
            StatusCode = 401
        });
        await _db.SaveChangesAsync();
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private async Task<(string access, string refresh)> IssueTokensAsync(ApplicationUser user, Guid? familyId = null)
    {
        var keyString = _config["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(keyString))
            throw new InvalidOperationException("Jwt:Key must be configured (Jwt__Key).");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new(ClaimTypes.Role, user.Role)
        };
        claims.AddRange(Permissions.ForRole(user.Role).Select(p => new Claim("permission", p)));
        if (user.EmployeeId is { } employeeId) claims.Add(new Claim("employee_id", employeeId.ToString()));
        var tenantKey = _config["Tenancy:Key"];
        if (!string.IsNullOrWhiteSpace(tenantKey)) claims.Add(new Claim("tenant_id", tenantKey));
        var modules = _config["Tenancy:EnabledModules"];
        if (!string.IsNullOrWhiteSpace(modules))
        {
            claims.Add(new Claim("module_cfg", "1"));
            foreach (var module in modules.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new Claim("module", module));
        }
        var issuer = _config["Jwt:Issuer"];
        var audience = _config["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be configured.");
        if (!int.TryParse(_config["Jwt:AccessMinutes"], out var accessMinutes) || accessMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessMinutes must be a positive integer.");
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(accessMinutes),
            signingCredentials: creds);
        var access = new JwtSecurityTokenHandler().WriteToken(token);

        var refresh = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        _db.RefreshTokens.Add(new RefreshToken
        {
            TokenHash = HashToken(refresh), FamilyId = familyId ?? Guid.NewGuid(),
            UserId = user.Id, ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
        });
        await _db.SaveChangesAsync();

        return (access, refresh);
    }
}

public record SetupRequest(string Username, string Password, string? Email, string? Name);
public record LoginRequest(string Username, string Password, string? Code = null);
public record RefreshRequest(string RefreshToken);
public record CreateAccountRequest(string Username, string Password, string? Email, string? Name, string? Role, Guid? EmployeeId = null);
public record SetRoleRequest(string Role);
public record SetEmployeeRequest(Guid? EmployeeId);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record TotpVerifyRequest(string Code);
public record TotpSetupRequest(string? Code);