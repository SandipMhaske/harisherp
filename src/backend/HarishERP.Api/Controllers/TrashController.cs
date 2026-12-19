using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/trash")]
[Authorize(Roles = "Owner,Admin")]
public sealed class TrashController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    public TrashController(AppDbContext db, ITenantContext tenant) { _db = db; _tenant = tenant; }

    [HttpGet]
    [RequirePermission("report.view")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var tenantKey = _tenant.TenantKey;
        var shared = _db.SharedTenantIsolation;
        return Ok(await _db.Invoices
            .IgnoreQueryFilters()
            .Where(i => i.IsTrashed && (shared ? i.TenantKey == tenantKey : (tenantKey == null || i.TenantKey == null || i.TenantKey == tenantKey)))
            .OrderByDescending(i => i.TrashedAtUtc)
            .Select(i => new
            {
                i.Id,
                i.InvoiceNumber,
                clientName = i.ClientNameSnapshot,
                trashedAt = i.TrashedAtUtc
            }).ToListAsync(ct));
    }

    [HttpPost("{id}/restore")]
    [RequirePermission("staff.edit")]
    public async Task<IActionResult> Restore(string id, CancellationToken ct)
    {
        var inv = await FindAsync(id, ct);
        if (inv is null) return NotFound();
        if (!inv.IsTrashed) return BadRequest(new { error = "Not in trash" });
        if (await _db.Invoices.AnyAsync(i => i.InvoiceNumber == inv.InvoiceNumber && i.Id != inv.Id, ct))
            return Conflict(new { error = "Invoice number already exists" });

        await InvoiceTrashService.ApplyStockAsync(_db, inv, restoring: true, ct);
        inv.IsTrashed = false;
        inv.TrashedAtUtc = null;
        if (inv.InvoiceType != "delivery-challan")
            await JournalPosting.PostOrReplace(_db, JournalPosting.BuildInvoice(inv), ct);
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, id = inv.Id, invoiceNumber = inv.InvoiceNumber });
    }

    [HttpDelete("{id}")]
    [RequirePermission("staff.delete")]
    public async Task<IActionResult> Purge(string id, CancellationToken ct)
    {
        var inv = await FindAsync(id, ct);
        if (inv is null || !inv.IsTrashed) return NotFound();
        // shortcut: the index row goes with the invoice; its file on disk is left for the
        // operator to clean, because storage layout lives in the attachments controller.
        var attachments = await _db.Attachments
            .Where(a => a.OwnerType == "invoice" && a.OwnerId == inv.Id).ToListAsync(ct);
        _db.Attachments.RemoveRange(attachments);
        if (inv.InvoiceType != "delivery-challan"
            && !await _db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.InvoiceNumber == inv.InvoiceNumber && i.Id != inv.Id && !i.IsTrashed, ct))
            await JournalPosting.RemoveByRefAsync(_db, $"bill-{inv.InvoiceNumber}", ct);
        _db.Invoices.Remove(inv);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private Task<Invoice?> FindAsync(string id, CancellationToken ct)
    {
        var tenantKey = _tenant.TenantKey;
        var shared = _db.SharedTenantIsolation;
        var query = _db.Invoices.IgnoreQueryFilters().Include(i => i.Items)
            .Where(i => shared ? i.TenantKey == tenantKey : (tenantKey == null || i.TenantKey == null || i.TenantKey == tenantKey));
        return Guid.TryParse(id, out var guid)
            ? query.FirstOrDefaultAsync(i => i.Id == guid, ct)
            : query.FirstOrDefaultAsync(i => i.InvoiceNumber == id, ct);
    }
}
