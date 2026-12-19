using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

/// <summary>
/// Minimum data-principal surface: export the personal data held for one client, and erase the
/// contact identity while keeping statute-bound financial records. Owner/Admin only.
/// </summary>
[ApiController]
[Route("api/privacy")]
[Authorize(Roles = "Owner,Admin")]
public sealed class PrivacyController : ControllerBase
{
    private readonly AppDbContext _db;
    public PrivacyController(AppDbContext db) => _db = db;

    [HttpGet("clients/{id:guid}")]
    public async Task<IActionResult> ClientData(Guid id, CancellationToken ct)
    {
        var c = await _db.Clients.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();

        var invoices = await _db.Invoices.AsNoTracking()
            .Where(i => i.ClientId == id)
            .OrderByDescending(i => i.InvoiceDate)
            .Select(i => new { i.InvoiceNumber, i.InvoiceDate, i.Total, i.PaymentStatus })
            .ToListAsync(ct);

        return Ok(new
        {
            exportedAtUtc = DateTime.UtcNow,
            client = new
            {
                c.Id, c.Name, c.Address, c.City, c.Pin, c.State, c.Country,
                c.Gstin, c.Email, c.Phone, c.Group, c.Route
            },
            invoices,
            note = "Invoice snapshots and tax records are retained after erasure where law requires it."
        });
    }

    [HttpPost("clients/{id:guid}/anonymize")]
    public async Task<IActionResult> Anonymize(Guid id, CancellationToken ct)
    {
        var c = await _db.Clients.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();

        // Keep the row and its financial links; remove the contact identity from the master.
        c.Name = $"Anonymised client {c.Id.ToString("N")[..8]}";
        c.Address = "";
        c.City = "";
        c.Pin = "";
        c.State = "";
        c.Gstin = "";
        c.Email = "";
        c.Phone = "";
        c.LutNumber = "";
        c.LutValidUpto = null;
        await _db.SaveChangesAsync(ct);

        var retained = await _db.Invoices.CountAsync(i => i.ClientId == id, ct);
        return Ok(new
        {
            c.Id,
            c.Name,
            retainedInvoices = retained,
            note = "Contact data erased from the client master; invoice snapshots remain for statutory retention. The mutation is in the audit trail."
        });
    }
}
