using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

using HarishERP.AuthServer.Data;
using HarishERP.AuthServer.Models;
using HarishERP.AuthServer.Services;

namespace HarishERP.AuthServer.Areas.Admin.Controllers;

[Area("Admin")]
[Route("Admin/Account")]
public class AccountController : Controller
{
    private readonly SignInManager<AppUser> _signInManager;
    private readonly UserManager<AppUser> _userManager;
    private readonly IConfiguration _config;
    private readonly AuthDbContext _db;

    public AccountController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, IConfiguration config, AuthDbContext db)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _config = config;
        _db = db;
    }

    [HttpGet("Login")]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost("Login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, string? totpCode = null, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError("", "Email and password are required.");
            return View();
        }

        var user = await _userManager.FindByEmailAsync(email);
        if (user == null)
            user = await _userManager.FindByNameAsync(email);
        if (user == null || !user.Active)
        {
            ModelState.AddModelError("", "Invalid login attempt.");
            return View();
        }

        // SaaS shares one auth database: tenant owners must not reach the operator console.
        // Only accounts outside a tenant (empty TenantKey) may sign in when provisioning is on.
        if (!string.IsNullOrWhiteSpace(_config["Provisioning:SharedSecret"]) && !string.IsNullOrEmpty(user.TenantKey))
        {
            ModelState.AddModelError("", "Invalid login attempt.");
            return View();
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            var totp = await _db.TotpSecrets.FirstOrDefaultAsync(t => t.UserId == user.Id && t.IsVerified);
            if (totp != null)
            {
                if (!TotpGuard.TryVerify(totp.SecretKey, totpCode, out var counter) || counter <= totp.LastCounter)
                {
                    ModelState.AddModelError("", "A valid 2FA code is required.");
                    return View();
                }
                totp.LastCounter = counter;
                await _db.SaveChangesAsync();
            }

            var principal = await _signInManager.CreateUserPrincipalAsync(user);
            await HttpContext.SignInAsync("AdminCookie",
                principal,
                new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });
            // Also sign in Identity cookie so OpenIddict /connect/authorize can complete code+PKCE.
            await _signInManager.SignInAsync(user, isPersistent: true);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        if (result.IsLockedOut)
            ModelState.AddModelError("", "Account locked out. Try again later.");
        else
            ModelState.AddModelError("", "Invalid login attempt.");

        return View();
    }

    [HttpPost("Logout")]
    [Authorize(Policy = "AdminCookie")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("AdminCookie");
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login");
    }

    [HttpGet("AccessDenied")]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}