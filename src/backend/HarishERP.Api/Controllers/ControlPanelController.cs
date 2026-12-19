using HarishERP.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/control-panel")]
[Authorize(Roles = "Owner,Admin")]
public sealed class ControlPanelController : ControllerBase
{
    [HttpGet("status")]
    [RequirePermission("audit.view")]
    public IActionResult Status() => Ok(new { status = "ok", version = "0.1.0" });

    [HttpPost("backup")]
    [RequirePermission("staff.edit")]
    public IActionResult Backup() => StatusCode(StatusCodes.Status501NotImplemented, new
    {
        message = "In-app backup is not implemented. Use the scheduled SQL Server backup job (see deployment/windows/README.md)."
    });
}