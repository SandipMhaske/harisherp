using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class SystemController : ControllerBase
{
    [HttpGet("version")]
    [AllowAnonymous]
    public IActionResult Version() => Ok(new { version = "0.1.0", name = "HarishERP" });
}