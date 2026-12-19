using HarishERP.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/config")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
public sealed class ConfigurationController(IEffectiveConfigurationService service) : ControllerBase
{
    [HttpGet("effective")]
    public async Task<IActionResult> GetEffective(CancellationToken ct)
    {
        var preview = await service.GetPreviewAsync(ct);
        return preview is null
            ? NotFound(new { error = "Effective configuration is unavailable for this deployment.", code = "config-unavailable" })
            : Ok(preview);
    }
}
