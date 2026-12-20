using System.Security.Claims;
using HarishERP.AuthServer.Authorization;
using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace HarishERP.AuthServer.Controllers;

public class AuthorizationController : Controller
{
    private readonly SignInManager<AppUser> _signInManager;
    private readonly UserManager<AppUser> _userManager;
    private readonly AuthDbContext _db;
    private readonly string _apiResource;

    public AuthorizationController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, AuthDbContext db, IConfiguration config)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _db = db;
        _apiResource = config["OpenIddict:ApiResource"] ?? throw new InvalidOperationException("OpenIddict:ApiResource must be configured.");
    }

    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest() ??
            throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        var result = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (!result.Succeeded)
        {
            return Challenge(new AuthenticationProperties
            {
                RedirectUri = Request.PathBase + Request.Path + QueryString.Create(
                    Request.HasFormContentType ? Request.Form.ToList() : Request.Query.ToList())
            }, IdentityConstants.ApplicationScheme);
        }

        var user = await _userManager.GetUserAsync(result.Principal) ??
            throw new InvalidOperationException("The user details cannot be retrieved.");
        if (!user.Active) return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

        return SignIn(await CreatePrincipalAsync(user, request.GetScopes()), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    [HttpPost("~/connect/token")]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting("auth")]
    [Produces("application/json")]
    public async Task<IActionResult> Exchange()
    {
        var request = HttpContext.GetOpenIddictServerRequest() ??
            throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        if (request.IsAuthorizationCodeGrantType() || request.IsRefreshTokenGrantType())
        {
            var result = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            var userId = result.Principal?.GetClaim(Claims.Subject);
            var user = userId is null ? null : await _userManager.FindByIdAsync(userId);
            if (user is null || !user.Active || !await _signInManager.CanSignInAsync(user))
            {
                return Forbid(properties: new AuthenticationProperties(new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
                    [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The user is no longer allowed to sign in."
                }), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }

            var principal = await CreatePrincipalAsync(user, result.Principal!.GetScopes());
            principal.SetResources(result.Principal!.GetResources());
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        if (request.IsPasswordGrantType())
        {
            var username = request.Username ?? string.Empty;
            var tenant = request.HasParameter("tenant") ? request.GetParameter("tenant").ToString()?.Trim().ToLowerInvariant() : null;
            if (string.IsNullOrWhiteSpace(tenant))
            {
                var configured = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Tenancy:Key"];
                if (!string.IsNullOrWhiteSpace(configured)) tenant = configured.Trim().ToLowerInvariant();
            }

            // Usernames are only unique per tenant; never pick an arbitrary tenant's user.
            IQueryable<AppUser> candidates;
            if (username.Contains('@'))
            {
                var normalizedEmail = _userManager.NormalizeEmail(username);
                candidates = _db.Users.Where(u => u.NormalizedEmail == normalizedEmail);
            }
            else
            {
                var normalized = _userManager.NormalizeName(username);
                candidates = _db.Users.Where(u => u.NormalizedUserName == normalized);
            }
            if (!string.IsNullOrWhiteSpace(tenant)) candidates = candidates.Where(u => u.TenantKey == tenant);
            var matches = await candidates.Take(2).ToListAsync();
            if (matches.Count > 1)
                return Forbid(properties: InvalidGrant("Company code is required."), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            var user = matches.SingleOrDefault();
            if (user is null || !user.Active)
                return Forbid(properties: InvalidGrant("Invalid username or password."), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

            var check = await _signInManager.CheckPasswordSignInAsync(user, request.Password ?? string.Empty, lockoutOnFailure: true);
            if (!check.Succeeded)
                return Forbid(properties: InvalidGrant("Invalid username or password."), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

            var totp = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == user.Id && t.IsVerified);
            if (totp is not null)
            {
                var code = request.HasParameter("totp_code") ? request.GetParameter("totp_code").ToString() : null;
                if (!TotpGuard.TryVerify(totp.SecretKey, code, out var counter) || counter <= totp.LastCounter)
                    return Forbid(properties: InvalidGrant("A valid 2FA code is required."), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
                totp.LastCounter = counter;
                await _db.SaveChangesAsync();
            }

            var principal = await CreatePrincipalAsync(user, request.GetScopes());
            principal.SetResources(_apiResource);
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        return BadRequest(new OpenIddictResponse
        {
            Error = Errors.UnsupportedGrantType,
            ErrorDescription = "The specified grant type is not supported."
        });
    }

    [HttpGet("~/connect/logout")]
    [HttpPost("~/connect/logout")]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return SignOut(new AuthenticationProperties { RedirectUri = "/" }, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    [HttpGet("~/connect/userinfo"), HttpPost("~/connect/userinfo")]
    [Produces("application/json")]
    public async Task<IActionResult> Userinfo()
    {
        var user = await _userManager.FindByIdAsync(User.GetClaim(Claims.Subject) ?? string.Empty);
        if (user is null)
        {
            return Challenge(properties: new AuthenticationProperties(new Dictionary<string, string?>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidToken,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The specified access token is no longer valid."
            }), authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        var claims = new Dictionary<string, object>(StringComparer.Ordinal) { [Claims.Subject] = user.Id };
        if (User.HasScope(Scopes.Email)) { claims[Claims.Email] = user.Email ?? string.Empty; claims[Claims.EmailVerified] = user.EmailConfirmed; }
        if (User.HasScope(Scopes.Profile)) { claims[Claims.Name] = user.UserName ?? string.Empty; claims["full_name"] = user.Name ?? string.Empty; claims["tenant_id"] = user.TenantKey ?? string.Empty; }
        if (User.HasScope(Scopes.Roles)) claims[Claims.Role] = (await _userManager.GetRolesAsync(user)).ToArray();
        return Ok(claims);
    }

    private async Task<ClaimsPrincipal> CreatePrincipalAsync(AppUser user, IEnumerable<string> scopes)
    {
        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        var identity = (ClaimsIdentity)principal.Identity!;
        var roles = await _userManager.GetRolesAsync(user);

        identity.SetClaim(Claims.Subject, user.Id)
                .SetClaim(Claims.Email, user.Email)
                .SetClaim(Claims.Name, user.UserName)
                .SetClaim("full_name", user.Name ?? string.Empty)
                .SetClaim("tenant_id", user.TenantKey ?? string.Empty);

        var role = roles.FirstOrDefault() ?? user.Role ?? "Staff";
        identity.SetClaim(Claims.Role, role);
        foreach (var r in roles.Distinct(StringComparer.OrdinalIgnoreCase))
            identity.AddClaim(new Claim(Claims.Role, r));
        // Match TokenService claim shape so ERP permission policies work.
        identity.SetClaim(ClaimTypes.NameIdentifier, user.Id);
        identity.SetClaim("branch_id", user.BranchId ?? string.Empty);
        identity.SetClaim("employee_id", user.EmployeeId ?? string.Empty);
        foreach (var permission in AuthPermissions.ForRole(user.Role ?? role))
            identity.AddClaim(new Claim("permission", permission));

        principal.SetScopes(scopes);
        principal.SetResources(_apiResource);

        foreach (var claim in principal.Claims)
        {
            claim.SetDestinations(claim.Type switch
            {
                Claims.Name or Claims.Email or Claims.Subject or "full_name" or "tenant_id" => new[] { Destinations.AccessToken, Destinations.IdentityToken },
                Claims.Role or "permission" or "module" or "module_cfg" or "branch_id" or "employee_id" => new[] { Destinations.AccessToken },
                ClaimTypes.NameIdentifier => new[] { Destinations.AccessToken, Destinations.IdentityToken },
                _ => new[] { Destinations.AccessToken }
            });
        }
        return principal;
    }

    private static AuthenticationProperties InvalidGrant(string description) => new(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description
    });
}
