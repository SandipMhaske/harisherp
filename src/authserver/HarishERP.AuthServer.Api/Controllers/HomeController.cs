using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.AuthServer.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return RedirectToAction("Login");
    }

    [HttpGet("login")]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return RedirectToAction("Login", "Account", new { area = "Admin", returnUrl });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public IActionResult LoginPost(string email, string password, string? returnUrl = null)
    {
        return RedirectToAction("Login", "Account", new { area = "Admin", returnUrl });
    }

    [HttpGet("logout")]
    public IActionResult Logout()
    {
        return RedirectToAction("Logout", "Account", new { area = "Admin" });
    }
}
