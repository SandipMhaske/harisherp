using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Tests;

[ApiController]
[AllowAnonymous]
[Route("api/test")]
public sealed class ThrowingController : ControllerBase
{
    [HttpGet("throw")]
    public IActionResult Throw() => throw new InvalidOperationException("test-only failure");
}
