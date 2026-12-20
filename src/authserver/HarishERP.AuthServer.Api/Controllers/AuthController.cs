using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Extensions;
using HarishERP.AuthServer.Services;
using HarishERP.AuthServer.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;

namespace HarishERP.AuthServer.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public partial class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly ITokenService _tokenService;
    private readonly AuthDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthController> _logger;
    private readonly IEmailSender? _emailSender;
    private readonly IDuoService? _duoService;
    private readonly ISMSSender? _smsSender;
    private readonly IWhatsAppSender? _whatsAppSender;
    public AuthController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        ITokenService tokenService,
        AuthDbContext db,
        IConfiguration config,
        ILogger<AuthController> logger,
        IEmailSender? emailSender = null,
        IDuoService? duoService = null,
        ISMSSender? smsSender = null,
        IWhatsAppSender? whatsAppSender = null)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _db = db;
        _config = config;
        _logger = logger;
        _emailSender = emailSender;
        _duoService = duoService;
        _smsSender = smsSender;
        _whatsAppSender = whatsAppSender;
    }

    // ================================================================
    // STATUS
    // ================================================================
    [HttpGet("status")]
    [AllowAnonymous]
    public IActionResult Status()
    {
        var userCount = _db.Users.Count();
        var user = HttpContext.User;

        return Ok(new
        {
            needsSetup = userCount == 0,
            authenticated = user.Identity?.IsAuthenticated ?? false,
            user = user.Identity?.IsAuthenticated == true ? new
            {
                username = user.FindFirstValue(ClaimTypes.Name),
                name = user.FindFirstValue("name"),
                role = user.FindFirstValue("role")
            } : null,
            accountCount = userCount
        });
    }

    // ================================================================
    // SETUP
    // ================================================================
    [HttpPost("setup")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Setup([FromBody] SetupRequest request)
    {
        var userCount = _db.Users.Count();
        if (userCount > 0)
            return Conflict(new { error = "An owner account already exists" });

        if (string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { error = "Password is required" });

        var issue = ValidatePasswordStrength(request.Password);
        if (issue != null)
            return BadRequest(new { error = issue });

        var user = new AppUser
        {
            UserName = request.Username,
            Email = request.Email,
            Name = request.Name ?? string.Empty,
            Role = "Owner",
            Active = true,
            TenantKey = ResolveTenant() ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        await EnsureRolesAsync();
        await _userManager.AddToRoleAsync(user, "Owner");

        var accessToken = _tokenService.GenerateAccessToken(user, new List<string> { "Owner" });
        var refreshToken = CreateRefreshToken(user.Id);

        _logger.LogInformation("Owner account created for {Username}", user.UserName);

        await _db.SaveChangesAsync();
        if (_emailSender != null && !string.IsNullOrWhiteSpace(user.Email))
            await _emailSender.SendEmailAsync(user.Email, "Welcome to HarishERP", $"<h2>Welcome {user.Name}!</h2><p>Your owner account has been created. You can now log in.</p>");

        AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, refreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
        return Ok(new
        {
            success = true,
            user = new { username = user.UserName, name = user.Name, role = user.Role }
        });
    }

    // ================================================================
    // LOGIN
    // ================================================================
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { error = "Username and password are required" });

        var tenant = ResolveTenant(request.Tenant);
        var normalized = _userManager.NormalizeName(request.Username);
        AppUser? user;
        if (tenant is not null)
        {
            user = await _db.Users.FirstOrDefaultAsync(u => u.TenantKey == tenant && u.NormalizedUserName == normalized);
        }
        else
        {
            var matches = await _db.Users.Where(u => u.NormalizedUserName == normalized).Take(2).ToListAsync();
            if (matches.Count > 1)
                return Unauthorized(new { error = "Company code required", tenantRequired = true });
            user = matches.FirstOrDefault();
        }

        if (user == null || !user.Active)
        {
            _logger.LogWarning("Login failed: unknown or inactive user {Username} (tenant: {Tenant})", request.Username, tenant);
            return Unauthorized(new { error = "Invalid username or password" });
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            var remaining = await _userManager.GetLockoutEndDateAsync(user);
            var remainingSeconds = remaining.HasValue
                ? (remaining.Value - DateTimeOffset.UtcNow).TotalSeconds
                : 0;
            return StatusCode(429, new
            {
                error = "Too many failed attempts. Try again later.",
                lockoutSeconds = remainingSeconds
            });
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            _logger.LogWarning("Login failed: bad password for {Username}", user.UserName);
            return Unauthorized(new { error = "Invalid username or password" });
        }

        // Check TOTP 2FA
        var totp = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == user.Id && t.IsVerified);
        if (totp != null)
        {
            var code = request.TotpCode ?? request.Code;
            if (string.IsNullOrWhiteSpace(code))
                return Ok(new { requires2FA = true, twoFactorRequired = true, method = "totp" });

            if (!TotpGuard.TryVerify(totp.SecretKey, code, out var counter) || counter <= totp.LastCounter)
            {
                _logger.LogWarning("Login failed: bad or replayed 2FA code for {Username}", user.UserName);
                return Unauthorized(new { error = "Invalid 2FA code" });
            }
            totp.LastCounter = counter;
            await _db.SaveChangesAsync();
        }

        // Check Duo 2FA
        if (_duoService != null && _duoService.IsConfigured)
        {
            // If Duo is configured, initiate Duo flow
            var duoAuthUri = _duoService.GenerateAuthUri(user.UserName ?? "", out var duoState);
            HttpContext.Response.Cookies.Append("duo_state", duoState, new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddMinutes(5)
            });
            // Store username/tenant in short-lived cookies for the callback
            HttpContext.Response.Cookies.Append("duo_username", user.UserName ?? "", new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddMinutes(5)
            });
            HttpContext.Response.Cookies.Append("duo_tenant", user.TenantKey ?? "", new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddMinutes(5)
            });

            return Ok(new { requires2FA = true, method = "duo", authUri = duoAuthUri, state = duoState });
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _tokenService.GenerateAccessToken(user, roles);
        var refreshToken = CreateRefreshToken(user.Id);

        _logger.LogInformation("Login successful for {Username} (role: {Role})", user.UserName, user.Role);

        await _db.SaveChangesAsync();
        AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, refreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
        return Ok(new
        {
            success = true,
            user = new { username = user.UserName, name = user.Name, role = user.Role }
        });
    }

    // ================================================================
    // LOGOUT
    // ================================================================
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
    {
        var rawRefresh = !string.IsNullOrWhiteSpace(request?.RefreshToken) ? request.RefreshToken : Request.Cookies[AuthCookies.RefreshToken];
        if (!string.IsNullOrWhiteSpace(rawRefresh))
        {
            await RevokeRefreshToken(rawRefresh);
        }
        await _signInManager.SignOutAsync();
        AuthCookies.ClearSession(Response, Request.IsHttps);
        return Ok(new { success = true });
    }

    [HttpPost("logout-all")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> LogoutAll()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var tokens = await _db.RefreshTokens.Where(t => t.UserId == userId && !t.Revoked).ToListAsync();
        foreach (var t in tokens)
        {
            t.Revoked = true;
            t.RevokedAt = DateTime.UtcNow.ToString("o");
            t.RevokedBy = "self";
        }
        await _db.SaveChangesAsync();
        AuthCookies.ClearSession(Response, Request.IsHttps);

        _logger.LogInformation("All sessions revoked for user {UserId}", userId);
        return Ok(new { success = true });
    }

    // ================================================================
    // REFRESH
    // ================================================================
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
    {
        var rawRefresh = !string.IsNullOrWhiteSpace(request?.RefreshToken) ? request.RefreshToken : Request.Cookies[AuthCookies.RefreshToken];
        if (string.IsNullOrWhiteSpace(rawRefresh))
            return BadRequest(new { error = "Refresh token is required" });

        var hash = HashToken(rawRefresh);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (stored == null || stored.ExpiresAt < DateTime.UtcNow)
        {
            AuthCookies.ClearSession(Response, Request.IsHttps);
            return Unauthorized(new { error = "Refresh token is invalid or expired" });
        }

        // A revoked token presented again is a replay: revoke its whole rotation chain.
        if (stored.Revoked)
        {
            var family = stored.FamilyId;
            var chain = family is { } f
                ? await _db.RefreshTokens.Where(t => t.FamilyId == f).ToListAsync()
                : new List<RefreshToken> { stored };
            foreach (var token in chain) token.Revoked = true;
            await _db.SaveChangesAsync();
            AuthCookies.ClearSession(Response, Request.IsHttps);
            return Unauthorized(new { error = "Refresh token is invalid or expired" });
        }

        var user = await _userManager.FindByIdAsync(stored.UserId);
        if (user == null || !user.Active)
        {
            AuthCookies.ClearSession(Response, Request.IsHttps);
            return Unauthorized(new { error = "User not found or inactive" });
        }

        stored.Revoked = true;
        stored.RevokedAt = DateTime.UtcNow.ToString("o");
        stored.RevokedBy = "rotated";
        var newRefreshToken = CreateRefreshToken(user.Id, stored.FamilyId);
        stored.ReplacedByToken = newRefreshToken.Id;

        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _tokenService.GenerateAccessToken(user, roles);

        await _db.SaveChangesAsync();
        AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, newRefreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));

        return Ok(new { success = true });
    }

    // ================================================================
    // ME
    // ================================================================
    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized(new { error = "Not signed in" });

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        var roles = await _userManager.GetRolesAsync(user);
        return Ok(new
        {
            id = user.Id,
            username = user.UserName,
            email = user.Email,
            name = user.Name,
            role = user.Role,
            roles,
            tenantKey = user.TenantKey,
            branchId = user.BranchId,
            active = user.Active
        });
    }

    // ================================================================
    // PASSWORD INFO
    // ================================================================
    [HttpGet("password-info")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public IActionResult PasswordInfo()
    {
        return Ok(new { minLength = 8, requireUppercase = true, requireLowercase = true, requireDigit = true, requireSpecial = false });
    }

    // ================================================================
    // CHANGE PASSWORD
    // ================================================================
    [HttpPost("change-password")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            return BadRequest(new { error = "Current password is required" });
        if (string.IsNullOrWhiteSpace(request.NewPassword))
            return BadRequest(new { error = "New password is required" });

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        var tokens = await _db.RefreshTokens.Where(t => t.UserId == user.Id && !t.Revoked).ToListAsync();
        foreach (var t in tokens)
        {
            t.Revoked = true;
            t.RevokedAt = DateTime.UtcNow.ToString("o");
            t.RevokedBy = "password-change";
        }
        await _db.SaveChangesAsync();

        _logger.LogInformation("Password changed for user {UserId}", userId);
        return Ok(new { success = true });
    }

    // ================================================================
    // FORGOT PASSWORD
    // ================================================================
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Email))
            return BadRequest(new { error = "Email is required" });

        var tenant = ResolveTenant(request.Tenant);
        var user = await FindByEmailAsync(request.Email, tenant);
        if (user == null || !await _userManager.IsEmailConfirmedAsync(user))
            return Ok(new { message = "If an account exists, a reset link has been sent." });

        var code = await _userManager.GeneratePasswordResetTokenAsync(user);
        var resetUrl = $"{_config["AngularAppUrl"]}/reset-password?code={Uri.EscapeDataString(code)}&email={Uri.EscapeDataString(request.Email)}";

        if (_emailSender != null)
            await _emailSender.SendEmailAsync(request.Email, "Reset Your Password", $"Click here to reset your password: {resetUrl}");

        _logger.LogInformation("Password reset requested for user {UserId}", user.Id);

        return Ok(new { success = true, message = "If an account exists, a reset link has been sent." });
    }

    // ================================================================
    // RESET PASSWORD
    // ================================================================
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Code) || string.IsNullOrWhiteSpace(request?.Email))
            return BadRequest(new { error = "Invalid request" });

        if (string.IsNullOrWhiteSpace(request.NewPassword))
            return BadRequest(new { error = "New password is required" });

        var issue = ValidatePasswordStrength(request.NewPassword);
        if (issue != null)
            return BadRequest(new { error = issue });

        var tenant = ResolveTenant(request.Tenant);
        var user = await FindByEmailAsync(request.Email, tenant);
        if (user == null)
            return BadRequest(new { error = "Invalid request" });

        var result = await _userManager.ResetPasswordAsync(user, request.Code, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        var tokens = await _db.RefreshTokens.Where(t => t.UserId == user.Id && !t.Revoked).ToListAsync();
        foreach (var t in tokens)
        {
            t.Revoked = true;
            t.RevokedAt = DateTime.UtcNow.ToString("o");
            t.RevokedBy = "password-reset";
        }
        await _db.SaveChangesAsync();

        _logger.LogInformation("Password reset for user {UserId}", user.Id);
        return Ok(new { success = true });
    }

    // ================================================================
    // ROLES
    // ================================================================
    [HttpGet("roles")]
    public IActionResult Roles()
    {
        return Ok(AuthPermissions.Roles.Select(r => new
        {
            key = r,
            label = r,
            permissions = AuthPermissions.ForRole(r)
        }).ToList());
    }

    // ================================================================
    // ACCOUNTS (Owner only)
    // ================================================================
    [HttpGet("accounts")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> GetAccounts()
    {
        var tenant = CurrentTenant();
        var users = await _db.Users
            .Where(u => u.TenantKey == tenant)
            .Select(u => new { u.Id, u.UserName, u.Email, u.Name, u.Role, u.EmployeeId, u.Active, u.CreatedAt })
            .ToListAsync();
        return Ok(users);
    }

    [HttpPost("accounts")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateAccountRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Password))
            return BadRequest(new { error = "Password is required" });

        var issue = ValidatePasswordStrength(request.Password);
        if (issue != null) return BadRequest(new { error = issue });

        var employeeId = string.IsNullOrWhiteSpace(request.EmployeeId) ? null : request.EmployeeId.Trim();
        if (employeeId != null && !Guid.TryParse(employeeId, out _))
            return BadRequest(new { error = "EmployeeId must be a GUID." });

        var role = AuthPermissions.Canonical(request.Role ?? "Staff");
        var user = new AppUser
        {
            UserName = request.Username,
            Email = request.Email,
            Name = request.Name ?? string.Empty,
            EmployeeId = employeeId,
            Role = role,
            Active = true,
            TenantKey = CurrentTenant(),
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        await _userManager.AddToRoleAsync(user, role);

        if (_emailSender != null && !string.IsNullOrWhiteSpace(user.Email))
            await _emailSender.SendEmailAsync(user.Email, "Welcome to HarishERP", $"<h2>Welcome {user.Name}!</h2><p>Your account has been created. You can now log in.</p>");

        return Ok(new { success = true, user = new { user.Id, user.UserName, user.Name, user.Role } });
    }

    [HttpPut("accounts/{username}/role")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> SetRole(string username, [FromBody] SetRoleRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Role))
            return BadRequest(new { error = "Role is required" });

        var user = await FindByNameAsync(username, CurrentTenant());
        if (user == null) return NotFound(new { error = "User not found" });
        var role = AuthPermissions.Canonical(request.Role);

        var currentRoles = await _userManager.GetRolesAsync(user);
        var toRemove = currentRoles.Where(r => !string.Equals(r, role, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!currentRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
        {
            var addResult = await _userManager.AddToRoleAsync(user, role);
            if (!addResult.Succeeded)
                return BadRequest(new { error = string.Join("; ", addResult.Errors.Select(e => e.Description)) });
        }

        if (toRemove.Count > 0)
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, toRemove);
            if (!removeResult.Succeeded)
                return BadRequest(new { error = string.Join("; ", removeResult.Errors.Select(e => e.Description)) });
        }

        user.Role = role;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
            return BadRequest(new { error = string.Join("; ", updateResult.Errors.Select(e => e.Description)) });

        return Ok(new { success = true, user = new { user.UserName, user.Role } });
    }

    [HttpPut("accounts/{username}/employee")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> SetEmployee(string username, [FromBody] SetEmployeeRequest request)
    {
        var user = await FindByNameAsync(username, CurrentTenant());
        if (user == null) return NotFound(new { error = "User not found" });

        var employeeId = string.IsNullOrWhiteSpace(request?.EmployeeId) ? null : request.EmployeeId.Trim();
        if (employeeId != null && !Guid.TryParse(employeeId, out _))
            return BadRequest(new { error = "EmployeeId must be a GUID." });

        user.EmployeeId = employeeId;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        return Ok(new { success = true, user = new { user.UserName, user.EmployeeId } });
    }

    [HttpPut("accounts/{username}/branch")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> SetBranch(string username, [FromBody] SetBranchRequest request)
    {
        var user = await FindByNameAsync(username, CurrentTenant());
        if (user == null) return NotFound(new { error = "User not found" });

        // server-issued `branch_id`; clients cannot choose a branch at login.
        user.BranchId = string.IsNullOrWhiteSpace(request?.BranchId) ? null : request.BranchId;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        return Ok(new { success = true, user = new { user.UserName, branchId = user.BranchId } });
    }

    [HttpDelete("accounts/{username}")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> DeleteAccount(string username)
    {
        var user = await FindByNameAsync(username, CurrentTenant());
        if (user == null) return NotFound(new { error = "User not found" });

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.Id == currentUserId)
            return BadRequest(new { error = "Cannot delete your own account" });

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        return Ok(new { success = true });
    }

    // ================================================================
    // AUDIT (own AuthServer database)
    // ================================================================
    [HttpGet("audit")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Audit([FromQuery] int days = 30)
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var tenant = CurrentTenant();
        var userIds = await _db.Users.Where(u => u.TenantKey == tenant).Select(u => u.Id).ToListAsync();
        var rows = (await _db.AuditLogs.Where(a => a.UserId != null && userIds.Contains(a.UserId)).ToListAsync())
            .Where(a => !DateTime.TryParse(a.CreatedAt, null, DateTimeStyles.RoundtripKind, out var created) || created >= since)
            .OrderByDescending(a => a.CreatedAt)
            .Take(200)
            .ToList();
        return Ok(rows);
    }

    [HttpGet("audit/stats")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> AuditStats([FromQuery] int days = 30)
    {
        var since = DateTime.UtcNow.AddDays(-days);
        var tenant = CurrentTenant();
        var userIds = await _db.Users.Where(u => u.TenantKey == tenant).Select(u => u.Id).ToListAsync();
        var count = (await _db.AuditLogs.Where(a => a.UserId != null && userIds.Contains(a.UserId)).ToListAsync())
            .Count(a => !DateTime.TryParse(a.CreatedAt, null, DateTimeStyles.RoundtripKind, out var created) || created >= since);
        return Ok(new { count });
    }

    // ================================================================
    // 2FA / TOTP
    // ================================================================
    [HttpPost("2fa/setup")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Setup2fa()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized(new { error = "Not signed in" });

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        var existing = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == userId);
        if (existing != null && existing.IsVerified)
            return BadRequest(new { error = "2FA is already enabled" });

        if (existing != null && !existing.IsVerified)
            _db.TotpSecrets.Remove(existing);

        var secretKey = GenerateRandomKey(20);
        var base32Secret = Base32Encode(secretKey);
        var username = User.FindFirstValue(ClaimTypes.Name) ?? userId;
        var otpauthUrl = $"otpauth://totp/HarishERP:{Uri.EscapeDataString(username)}?secret={base32Secret}&issuer=HarishERP";

        _db.TotpSecrets.Add(new TotpSecret { UserId = userId, SecretKey = base32Secret, IsVerified = false });
        await _db.SaveChangesAsync();

        return Ok(new { success = true, secret = base32Secret, otpauthUrl });
    }

    [HttpPost("2fa/verify")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Verify2fa([FromBody] VerifyTotpRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized(new { error = "Not signed in" });

        var totp = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == userId);
        if (totp == null)
            return BadRequest(new { error = "No pending 2FA setup found" });

        if (!TotpGuard.TryVerify(totp.SecretKey, request.Code, out var counter) || counter <= totp.LastCounter)
            return BadRequest(new { error = "Invalid 2FA code" });

        totp.IsVerified = true;
        totp.LastCounter = counter;
        totp.VerifiedAt = DateTime.UtcNow;
        var owner = await _userManager.FindByIdAsync(userId);
        if (owner != null) await _userManager.SetTwoFactorEnabledAsync(owner, true);
        await _db.SaveChangesAsync();

        _logger.LogInformation("2FA enabled for user {UserId}", userId);
        return Ok(new { success = true });
    }

    [HttpPost("2fa/disable")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Disable2fa([FromBody] DisableTotpRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized(new { error = "Not signed in" });

        var totp = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == userId && t.IsVerified);
        if (totp == null)
            return BadRequest(new { error = "2FA is not enabled" });

        if (!TotpGuard.TryVerify(totp.SecretKey, request.TotpCode, out var counter) || counter <= totp.LastCounter)
            return BadRequest(new { error = "Invalid 2FA code" });

        _db.TotpSecrets.Remove(totp);
        var owner = await _userManager.FindByIdAsync(userId);
        if (owner != null) await _userManager.SetTwoFactorEnabledAsync(owner, false);
        await _db.SaveChangesAsync();

        _logger.LogInformation("2FA disabled for user {UserId}", userId);
        return Ok(new { success = true });
    }

    // ================================================================
    // DUO 2FA
    // ================================================================
    [HttpGet("duo/status")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public IActionResult DuoStatus()
    {
        return Ok(new { configured = _duoService?.IsConfigured ?? false });
    }

    [HttpPost("duo/initiate")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [EnableRateLimiting("auth")]
    public IActionResult DuoInitiate()
    {
        if (_duoService == null || !_duoService.IsConfigured)
            return BadRequest(new { error = "Duo is not configured" });

        var username = User.FindFirstValue(ClaimTypes.Name) ?? "";
        var authUri = _duoService.GenerateAuthUri(username, out var state);

        HttpContext.Response.Cookies.Append("duo_state", state, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddMinutes(5)
        });

        return Ok(new { authUri, state });
    }

    [HttpGet("duo/callback")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public IActionResult DuoCallback(string duo_code, string state)
    {
        if (string.IsNullOrWhiteSpace(duo_code))
            return Redirect($"{_config["AngularAppUrl"]}/login?error=duo_failed");

        var storedState = Request.Cookies["duo_state"];
        if (string.IsNullOrWhiteSpace(storedState) || storedState != state)
        {
            _logger.LogWarning("Duo state mismatch");
            return Redirect($"{_config["AngularAppUrl"]}/login?error=duo_state_mismatch");
        }

        return Redirect($"{_config["AngularAppUrl"]}/duo-callback?duo_code={Uri.EscapeDataString(duo_code)}&state={Uri.EscapeDataString(state)}");
    }

    [HttpPost("duo/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> DuoVerify([FromBody] DuoVerifyRequest request)
    {
        if (_duoService == null || !_duoService.IsConfigured)
            return BadRequest(new { error = "Duo is not configured" });

        var storedState = Request.Cookies["duo_state"];
        var username = Request.Cookies["duo_username"];
        var tenant = Request.Cookies["duo_tenant"] ?? "";
        if (string.IsNullOrWhiteSpace(storedState) || string.IsNullOrWhiteSpace(username) ||
            !string.Equals(storedState, request.State, StringComparison.Ordinal))
            return Unauthorized(new { error = "Duo state is invalid or expired" });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == username && u.TenantKey == tenant);
        if (user == null || !user.Active) return Unauthorized(new { error = "User not found" });

        try
        {
            var result = await _duoService.ExchangeCodeAsync(request.DuoCode, user.UserName ?? "");
            if (result.AuthResult.Result != "allow")
            {
                _logger.LogWarning("Duo verification failed for user {Username}: {Result}", user.UserName, result.AuthResult.Result);
                return Unauthorized(new { error = "Duo verification failed" });
            }

            var roles = await _userManager.GetRolesAsync(user);
            var accessToken = _tokenService.GenerateAccessToken(user, roles);
            var refreshToken = CreateRefreshToken(user.Id);
            await _db.SaveChangesAsync();
            Response.Cookies.Delete("duo_state");
            Response.Cookies.Delete("duo_username");
            Response.Cookies.Delete("duo_tenant");

            _logger.LogInformation("Duo 2FA verified for user {Username}", user.UserName);
            AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, refreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
            return Ok(new { success = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Duo verification error for user {Username}", user.UserName);
            return BadRequest(new { error = "Duo verification failed" });
        }
    }

    // ================================================================
    // EMAIL CONFIRMATION
    // ================================================================
    [HttpPost("send-verification-email")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendVerificationEmail()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        if (string.IsNullOrWhiteSpace(user.Email))
            return BadRequest(new { error = "No email address configured" });

        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var callbackUrl = $"{_config["AngularAppUrl"]}/confirm-email?userId={Uri.EscapeDataString(user.Id)}&code={Uri.EscapeDataString(code)}";

        if (_emailSender != null)
            await _emailSender.SendEmailConfirmationAsync(user.Email, callbackUrl);



        _logger.LogInformation("Verification email sent to {Email}", user.Email);
        return Ok(new { success = true, message = "Verification email sent. Please check your email." });
    }

    [HttpGet("confirm-email")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmEmail(string userId, string code)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
            return BadRequest(new { error = "Invalid request" });

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
            return BadRequest(new { error = "User not found" });

        var result = await _userManager.ConfirmEmailAsync(user, code);
        if (!result.Succeeded)
            return BadRequest(new { error = "Email confirmation failed", details = result.Errors.Select(e => e.Description) });

        _logger.LogInformation("Email confirmed for user {UserId}", userId);
        return Ok(new { success = true, message = "Email confirmed successfully" });
    }

    // ================================================================
    // SET PASSWORD (for external login users)
    // ================================================================
    [HttpPost("set-password")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SetPassword([FromBody] SetPasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword))
            return BadRequest(new { error = "New password is required" });

        var issue = ValidatePasswordStrength(request.NewPassword);
        if (issue != null)
            return BadRequest(new { error = issue });

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        var hasPassword = await _userManager.HasPasswordAsync(user);
        if (hasPassword)
            return BadRequest(new { error = "User already has a password. Use change-password instead." });

        var result = await _userManager.AddPasswordAsync(user, request.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join("; ", result.Errors.Select(e => e.Description)) });

        _logger.LogInformation("Password set for user {UserId}", userId);
        return Ok(new { success = true, message = "Password set successfully" });
    }

    // ================================================================
    // 2FA RECOVERY CODES
    // ================================================================
    [HttpPost("2fa/recovery-codes")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> GenerateRecoveryCodes()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        if (!user.TwoFactorEnabled)
            return BadRequest(new { error = "2FA is not enabled. Enable 2FA first." });

        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        _logger.LogInformation("Recovery codes generated for user {UserId}", userId);

        return Ok(new { success = true, recoveryCodes = (recoveryCodes ?? Enumerable.Empty<string>()).ToArray() });
    }

    [HttpPost("2fa/reset-authenticator")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetAuthenticator()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        await _userManager.SetTwoFactorEnabledAsync(user, false);
        await _userManager.ResetAuthenticatorKeyAsync(user);
        var secrets = await _db.TotpSecrets.Where(t => t.UserId == userId).ToListAsync();
        if (secrets.Count > 0) _db.TotpSecrets.RemoveRange(secrets);
        var tokens = await _db.UserTokens
            .Where(t => t.UserId == userId && t.Name == "RecoveryCodes").ToListAsync();
        if (tokens.Count > 0) _db.UserTokens.RemoveRange(tokens);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Authenticator reset for user {UserId}", userId);

        return Ok(new { success = true, message = "Authenticator reset. You can now set up 2FA again." });
    }

    // ================================================================
    // SMS / WHATSAPP OTP
    // ================================================================
    [HttpPost("sms/send-otp")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendSmsOtp([FromBody] SendSmsOtpRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
            return BadRequest(new { error = "Phone number is required" });

        // Generate a 6-digit OTP
        var otp = Random.Shared.Next(100000, 999999).ToString();

        // Store OTP in a temporary way (in production, use a cache/DB with expiry)
        // For now, log it (in production, store securely)
        _logger.LogInformation("SMS OTP for {Phone}: {Otp}", request.PhoneNumber, otp);

        if (_smsSender != null)
            await _smsSender.SendSmsAsync(request.PhoneNumber, $"Your HarishERP verification code is: {otp}. Valid for 5 minutes.");

        return Ok(new { success = true, message = "OTP sent via SMS" });
    }

    [HttpPost("whatsapp/send-otp")]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> SendWhatsAppOtp([FromBody] SendWhatsAppOtpRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound(new { error = "User not found" });

        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
            return BadRequest(new { error = "Phone number is required" });

        var otp = Random.Shared.Next(100000, 999999).ToString();
        _logger.LogInformation("WhatsApp OTP for {Phone}: {Otp}", request.PhoneNumber, otp);

        if (_whatsAppSender != null)
        {
            var countryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? _config["Sms:DefaultCountryCode"] : request.CountryCode;
            if (string.IsNullOrWhiteSpace(countryCode))
                throw new InvalidOperationException("Sms:DefaultCountryCode must be configured when no country code is supplied.");
            await _whatsAppSender.SendWhatsAppAsync(countryCode, request.PhoneNumber, $"Your HarishERP verification code is: {otp}. Valid for 5 minutes.");
        }

        return Ok(new { success = true, message = "OTP sent via WhatsApp" });
    }

    // ================================================================
    // EXTERNAL LOGIN (Google / GitHub)
    // ================================================================
    [HttpPost("external-login/{provider}")]
    [HttpGet("external-login/{provider}")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public IActionResult ExternalLogin(string provider)
    {
        var supportedProviders = new[] { "Google" };
        if (!supportedProviders.Contains(provider))
            return BadRequest(new { error = "Unsupported provider" });

        var properties = new AuthenticationProperties
        {
            RedirectUri = "/api/auth/external-login/callback",
            Items =
            {
                { "provider", provider },
                { "angularAppUrl", _config["AngularAppUrl"] ?? string.Empty }
            }
        };
        return Challenge(properties, provider);
    }

    [HttpGet("external-login/callback")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ExternalLoginCallback()
    {
        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info == null)
        {
            return Redirect($"{_config["AngularAppUrl"]}/login?error=external_login_failed");
        }

        var provider = info.LoginProvider;
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email;

        // External providers skip the local TOTP prompt; do not mint tokens for TOTP-protected accounts.
        async Task<bool> HasVerifiedTotp(string userId) =>
            await _db.TotpSecrets.AnyAsync(t => t.UserId == userId && t.IsVerified);

        var signInResult = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false);
        if (signInResult.Succeeded)
        {
            var user = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            if (user != null && user.Active)
            {
                if (await HasVerifiedTotp(user.Id))
                {
                    await _signInManager.SignOutAsync();
                    return Redirect($"{_config["AngularAppUrl"]}/login?error=2fa_requires_password");
                }
                var roles = await _userManager.GetRolesAsync(user);
                var accessToken = _tokenService.GenerateAccessToken(user, roles);
                var refreshToken = CreateRefreshToken(user.Id);
                await _db.SaveChangesAsync();
                _logger.LogInformation("External login success: {Provider} for user {Username}", provider, user.UserName);
                AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, refreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
                return Ok(new { success = true, user = new { username = user.UserName, name = user.Name, role = user.Role, provider } });
            }
        }

        var tenant = ResolveTenant();
        if (!string.IsNullOrEmpty(email))
        {
            var existingUser = await FindByEmailAsync(email, tenant);
            if (existingUser != null)
            {
                if (!existingUser.Active)
                    return Redirect($"{_config["AngularAppUrl"]}/login?error=account_inactive");
                if (await HasVerifiedTotp(existingUser.Id))
                    return Redirect($"{_config["AngularAppUrl"]}/login?error=2fa_requires_password");

                var linkResult = await _userManager.AddLoginAsync(existingUser, info);
                if (linkResult.Succeeded)
                {
                    var linkedRoles = await _userManager.GetRolesAsync(existingUser);
                    var linkedAccessToken = _tokenService.GenerateAccessToken(existingUser, linkedRoles);
                    var linkedRefreshToken = CreateRefreshToken(existingUser.Id);
                    await _db.SaveChangesAsync();
                    _logger.LogInformation("External login linked: {Provider} for user {Username}", provider, existingUser.UserName);
                    AuthCookies.SetLegacySession(Response, Request.IsHttps, linkedAccessToken, linkedRefreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
                    return Ok(new { success = true, user = new { username = existingUser.UserName, name = existingUser.Name, role = existingUser.Role, provider } });
                }
            }

            var newUser = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                Name = name ?? string.Empty,
                Role = "Viewer",
                Active = true,
                TenantKey = tenant ?? string.Empty
            };

            var createResult = await _userManager.CreateAsync(newUser);
            if (!createResult.Succeeded)
            {
                _logger.LogWarning("External login user creation failed: {Errors}", string.Join("; ", createResult.Errors.Select(e => e.Description)));
                return Redirect($"{_config["AngularAppUrl"]}/login?error=user_creation_failed");
            }

            await _userManager.AddLoginAsync(newUser, info);
            await _userManager.AddToRoleAsync(newUser, "Viewer");

            if (_emailSender != null && !string.IsNullOrWhiteSpace(newUser.Email))
                await _emailSender.SendEmailAsync(newUser.Email, "Welcome to HarishERP", $"<h2>Welcome {newUser.Name}!</h2><p>Your account has been created via external login. You can now log in.</p>");

            var roles = await _userManager.GetRolesAsync(newUser);
            var accessToken = _tokenService.GenerateAccessToken(newUser, roles);
            var refreshToken = CreateRefreshToken(newUser.Id);
            await _db.SaveChangesAsync();
            _logger.LogInformation("External login new user: {Provider} for user {Username}", provider, newUser.UserName);
            AuthCookies.SetLegacySession(Response, Request.IsHttps, accessToken, refreshToken.RawToken, AuthCookies.RefreshTokenDays(_config));
            return Ok(new { success = true, user = new { username = newUser.UserName, name = newUser.Name, role = newUser.Role, provider } });
        }

        return Redirect($"{_config["AngularAppUrl"]}/login?error=external_login_failed");
    }

    // ================================================================
    // PRIVATE HELPERS
    // ================================================================
    private RefreshToken CreateRefreshToken(string userId, Guid? familyId = null)
    {
        var rawToken = _tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            UserId = userId,
            RawToken = rawToken,
            TokenHash = HashToken(rawToken),
            FamilyId = familyId ?? Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddDays(AuthCookies.RefreshTokenDays(_config))
        };
        _db.RefreshTokens.Add(refreshToken);
        return refreshToken;
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private async Task RevokeRefreshToken(string token)
    {
        var hash = HashToken(token);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (stored != null && !stored.Revoked)
        {
            stored.Revoked = true;
            stored.RevokedAt = DateTime.UtcNow.ToString("o");
            stored.RevokedBy = "self";
            await _db.SaveChangesAsync();
        }
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var role in new[] { "Owner", "Admin", "Staff", "Viewer" })
        {
            if (!await _db.Roles.AnyAsync(r => r.Name == role))
            {
                _db.Roles.Add(new IdentityRole { Name = role, NormalizedName = role.ToUpperInvariant() });
            }
        }
        await _db.SaveChangesAsync();
    }

    private static byte[] GenerateRandomKey(int length)
    {
        var bytes = new byte[length];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return bytes;
    }

    private static string Base32Encode(byte[] data)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new System.Text.StringBuilder();
        var bits = 0;
        var value = 0;
        foreach (var b in data)
        {
            value = (value << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                result.Append(alphabet[(value >> (bits - 5)) & 0x1F]);
                bits -= 5;
            }
        }
        if (bits > 0)
            result.Append(alphabet[(value << (5 - bits)) & 0x1F]);
        return result.ToString();
    }

    // ================================================================
    // TENANT RESOLUTION
    // ================================================================
    // Order: explicit login field > reverse-proxy header (subdomain) > single-tenant config.
    private string? ResolveTenant(string? explicitTenant = null)
    {
        var raw = explicitTenant
            ?? Request.Headers["X-Tenant"].FirstOrDefault()
            ?? _config["Tenancy:Key"];
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToLowerInvariant();
    }

    private string CurrentTenant() => ResolveTenant(User.FindFirstValue("tenant_id")) ?? string.Empty;

    private Task<AppUser?> FindByNameAsync(string username, string? tenant)
    {
        var normalized = _userManager.NormalizeName(username);
        return _db.Users.FirstOrDefaultAsync(u => u.TenantKey == (tenant ?? "") && u.NormalizedUserName == normalized);
    }

    private Task<AppUser?> FindByEmailAsync(string email, string? tenant)
    {
        var normalized = _userManager.NormalizeEmail(email);
        return _db.Users.FirstOrDefaultAsync(u => u.TenantKey == (tenant ?? "") && u.NormalizedEmail == normalized);
    }

    private static string? ValidatePasswordStrength(string? password)
    {
        if (string.IsNullOrWhiteSpace(password)) return "Password is required";
        if (password.Length < 8) return "Password must be at least 8 characters";
        if (!password.Any(char.IsUpper)) return "Password must contain an uppercase letter";
        if (!password.Any(char.IsLower)) return "Password must contain a lowercase letter";
        if (!password.Any(char.IsDigit)) return "Password must contain a digit";
        return null;
    }
}

// ================================================================
// REQUEST MODELS
// ================================================================
public class SetupRequest
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Name { get; set; }
    public string? Password { get; set; }
}

public class LoginRequest
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? TotpCode { get; set; }
    // SaaS: company code / tenant slug. Empty on single-tenant installs.
    public string? Tenant { get; set; }
    // Legacy HarishERP clients send the code as "code".
    public string? Code { get; set; }
}

public class LogoutRequest
{
    public string? RefreshToken { get; set; }
}

public class RefreshRequest
{
    public string? RefreshToken { get; set; }
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    public string? Email { get; set; }
    public string? Tenant { get; set; }
}

public class ResetPasswordRequest
{
    public string? Code { get; set; }
    public string? Email { get; set; }
    public string? NewPassword { get; set; }
    public string? Tenant { get; set; }
}

public class CreateAccountRequest
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Name { get; set; }
    public string? Password { get; set; }
    public string? EmployeeId { get; set; }
    public string? Role { get; set; }
}

public class SetEmployeeRequest
{
    public string? EmployeeId { get; set; }
}

public sealed class SetBranchRequest
{
    public string? BranchId { get; set; }
}

public class SetRoleRequest
{
    public string Role { get; set; } = string.Empty;
}

public class VerifyTotpRequest
{
    public string Code { get; set; } = string.Empty;
}

public class DisableTotpRequest
{
    public string TotpCode { get; set; } = string.Empty;
}

public class DuoVerifyRequest
{
    public string DuoCode { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
}

public class SetPasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}

public class SendSmsOtpRequest
{
    public string PhoneNumber { get; set; } = string.Empty;
}

public class SendWhatsAppOtpRequest
{
    public string CountryCode { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
}

