using HarishERP.Api.Authorization;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/einvoice")]
[Authorize]
[RequirePermission("gst.view")]
[RequireModule("gst")]
public sealed class EInvoiceController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    public EInvoiceController(AppDbContext db, IConfiguration config) { _db = db; _config = config; }

    // Off until a signed GSP/IRP adapter is installed; a local reference is not a filed IRN.
    private bool Enabled => _config.GetValue<bool>("EInvoice:Enabled");

    [HttpPost("{invoiceId:guid}/generate")]
    public async Task<IActionResult> Generate(Guid invoiceId, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(StatusCodes.Status501NotImplemented,
            new { error = "E-invoice integration is not configured. Install a signed GSP/IRP adapter, then set EInvoice:Enabled." });

        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        if (inv.EInvoiceStatus is "local-reference" or "generated") return Ok(inv);
        // shortcut: local reference only; real NIC/IRP integration is a separate signed adapter.
        inv.EInvoiceIrn = inv.EInvoiceIrn.Length > 0 ? inv.EInvoiceIrn : $"LOCAL-{Guid.NewGuid():N}";
        inv.EInvoiceAckNo = inv.EInvoiceAckNo.Length > 0 ? inv.EInvoiceAckNo : "LOCAL";
        inv.EInvoiceAckAt = DateTime.UtcNow;
        inv.EInvoiceStatus = "local-reference";
        inv.EInvoiceQrPayload = $"LOCAL-IRN:{inv.EInvoiceIrn}|INV:{inv.InvoiceNumber}|DT:{inv.InvoiceDate:dd-MM-yyyy}|TOT:{inv.Total:0.00}";
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.EInvoiceIrn, inv.EInvoiceAckNo, inv.EInvoiceAckAt, inv.EInvoiceStatus, inv.EInvoiceQrPayload });
    }

    [HttpPost("{invoiceId:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid invoiceId, [FromBody] ReasonReq req, CancellationToken ct)
    {
        if (!Enabled) return StatusCode(StatusCodes.Status501NotImplemented,
            new { error = "E-invoice integration is not configured. Install a signed GSP/IRP adapter, then set EInvoice:Enabled." });

        var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        if (inv.EInvoiceStatus is not ("local-reference" or "generated")) return BadRequest(new { error = "Only a generated e-invoice can be cancelled" });
        inv.EInvoiceStatus = "cancelled";
        inv.EInvoiceQrPayload = "";
        inv.EInvoiceCancelReason = req.Reason ?? "";
        await _db.SaveChangesAsync(ct);
        return Ok(new { inv.Id, inv.EInvoiceStatus, inv.EInvoiceCancelReason });
    }

    public sealed record ReasonReq(string? Reason);
}
