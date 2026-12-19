using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/print-settings")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
public sealed class PrintSettingsController : ControllerBase
{
    private static readonly Lazy<JsonElement> Presets = new(Load);

    /// <summary>Legacy `printSettings.js`: app-wide defaults + retail/freelancer/... business presets.</summary>
    [HttpGet("presets")]
    public ActionResult Presets_( ) => Ok(Presets.Value);

    private static JsonElement Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "print-presets.json");
        return JsonDocument.Parse(System.IO.File.ReadAllText(path)).RootElement.Clone();
    }
}
