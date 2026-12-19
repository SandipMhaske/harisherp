using HarishERP.Api.Authorization;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/eway-bills")]
[Authorize]
[RequirePermission("gst.view")]
[RequireModule("gst")]
public sealed class EWayBillsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    public EWayBillsController(AppDbContext db, IConfiguration config) { _db = db; _config = config; }

    // Off until a signed NIC adapter is installed; a local reference is not a filed e-way bill.
    private bool Enabled => _config.GetValue<bool>("EInvoice:Enabled");

    [HttpPost("{invoiceId:guid}/generate")]
    public async Task<IActionResult> Generate(Guid invoiceId, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(StatusCodes.Status501NotImplemented,
            new { error = "E-way bill integration is not configured. Install a signed NIC adapter, then set EInvoice:Enabled." });

        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        if (inv.EWayBillStatus is "local-reference" or "generated") return Ok(new { inv.Id, inv.EWayBillNo, inv.EWayBillStatus, inv.EWayBillValidUpto });
        // shortcut: local reference only; real NIC integration is a separate signed adapter.
        inv.EWayBillNo = string.IsNullOrWhiteSpace(inv.EWayBillNo) ? $"LOCAL-EWB{DateTime.UtcNow:yyyyMMddHHmmssfff}" : inv.EWayBillNo;
        inv.EWayBillStatus = "local-reference";
        // No legal validity date is invented; only the NIC response can set one.
        inv.EWayBillValidUpto = null;
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.EWayBillNo, inv.EWayBillStatus, inv.EWayBillValidUpto });
    }

    [HttpPost("{invoiceId:guid}/extend")]
    public async Task<IActionResult> Extend(Guid invoiceId, [FromBody] ExtendReq req, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(StatusCodes.Status501NotImplemented,
            new { error = "E-way bill integration is not configured. Install a signed NIC adapter, then set EInvoice:Enabled." });

        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        if (inv.EWayBillStatus is not ("local-reference" or "generated")) return BadRequest(new { error = "Only a generated e-way bill can be extended" });
        inv.EWayBillValidUpto = (inv.EWayBillValidUpto ?? DateTime.UtcNow).AddDays(Math.Clamp(req.Days <= 0 ? 1 : req.Days, 1, 30));
        inv.EWayBillStatus = "local-reference";
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.EWayBillNo, inv.EWayBillStatus, inv.EWayBillValidUpto });
    }

    [HttpPost("{invoiceId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid invoiceId, [FromBody] ReasonReq? req, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(StatusCodes.Status501NotImplemented,
            new { error = "E-way bill integration is not configured. Install a signed NIC adapter, then set EInvoice:Enabled." });

        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        if (inv.EWayBillStatus is not ("local-reference" or "generated")) return BadRequest(new { error = "Only a generated e-way bill can be cancelled" });
        inv.EWayBillStatus = "cancelled";
        inv.EWayBillCancelReason = req?.Reason ?? "";
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.EWayBillStatus, inv.EWayBillCancelReason });
    }

    [HttpPost("{invoiceId:guid}/transport")]
    public async Task<IActionResult> SaveTransport(Guid invoiceId, [FromBody] TransportReq req, CancellationToken ct)
    {
        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        inv.TransportPayloadJson = req.PayloadJson ?? "";
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.TransportPayloadJson });
    }

    public sealed record ReasonReq(string? Reason);
    public sealed record ExtendReq(int Days);
    public sealed record TransportReq(string? PayloadJson);
}
