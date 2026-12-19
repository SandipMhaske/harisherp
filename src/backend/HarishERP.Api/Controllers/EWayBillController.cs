using HarishERP.Api.Authorization;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/eway-bill")]
[Authorize]
[RequirePermission("gst.view")]
[RequireModule("gst")]
public sealed class EWayBillController : ControllerBase
{
    private readonly AppDbContext _db;
    public EWayBillController(AppDbContext db) => _db = db;

    [HttpGet("{invoiceId:guid}")]
    public async Task<IActionResult> Get(Guid invoiceId, CancellationToken ct)
    {
        var inv = await _db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (inv is null) return NotFound();
        return Ok(new
        {
            invoiceNumber = inv.InvoiceNumber,
            invoiceDate = inv.InvoiceDate,
            total = inv.Total,
            totalTaxAmount = inv.TotalTaxAmount,
            items = inv.Items.Select(i => new { i.ProductNameSnapshot, i.HsnCodeSnapshot, i.Quantity, i.Rate, i.TaxPercent, i.Taxable, i.Tax })
        });
    }
}