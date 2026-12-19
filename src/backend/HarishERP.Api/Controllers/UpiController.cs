using HarishERP.Api.Services;
using HarishERP.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/upi")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
public sealed class UpiController : ControllerBase
{
    /// <summary>UPI payload for a bill, e.g. to render in a print template.</summary>
    [HttpGet("uri")]
    public ActionResult<object> Uri([FromQuery] string upiId, [FromQuery] string? name,
        [FromQuery] decimal amount, [FromQuery] string? note)
    {
        if (!Utilities.IsValidUpiId(upiId))
            return BadRequest(new { error = "Enter a valid UPI ID, e.g. name@bank" });
        if (amount <= 0) return BadRequest(new { error = "Amount must be greater than zero" });
        return Ok(new { uri = UpiQr.BuildUri(upiId, name, amount, note) });
    }

    /// <summary>PNG QR for the same payload. Frontend caches it per bill.</summary>
    [HttpGet("qr")]
    public ActionResult Qr([FromQuery] string upiId, [FromQuery] string? name,
        [FromQuery] decimal amount, [FromQuery] string? note)
    {
        if (!Utilities.IsValidUpiId(upiId))
            return BadRequest(new { error = "Enter a valid UPI ID, e.g. name@bank" });
        if (amount <= 0) return BadRequest(new { error = "Amount must be greater than zero" });
        var png = UpiQr.Png(UpiQr.BuildUri(upiId, name, amount, note));
        return File(png, "image/png");
    }
}
