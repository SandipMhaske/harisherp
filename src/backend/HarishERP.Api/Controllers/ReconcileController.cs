using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
[RequireModule("inventory")]
public sealed class ReconcileController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReconcileController(AppDbContext db) => _db = db;

    /// <summary>
    /// Recompute product stock from batch quantities. Products without batches keep their
    /// manually maintained stock (never zeroed). Pass <c>?apply=true</c> to write the result.
    /// </summary>
    [HttpPost("reconcile-stock")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> ReconcileStock([FromQuery] bool apply = false, CancellationToken ct = default)
    {
        var products = await _db.Products.ToListAsync(ct);
        var batches = await _db.ProductBatches
            .Where(b => !b.Blocked && !b.Quarantined)
            .ToListAsync(ct);
        var batchQty = batches
            .GroupBy(b => b.ProductId)
            .ToDictionary(g => g.Key, g => Math.Round(g.Sum(b => Math.Max(0m, b.AvailableQty)), 3));

        var diffs = new List<object>();
        var changed = 0;
        foreach (var p in products)
        {
            if (!batchQty.TryGetValue(p.Id, out var expected)) continue;
            var diff = Math.Round(expected - p.Stock, 3);
            if (diff == 0) continue;
            diffs.Add(new { productId = p.Id, name = p.Name, stock = p.Stock, batchQty = expected, diff });
            if (!apply) continue;
            p.Stock = expected;
            _db.StockMoves.Add(new StockMove
            {
                ProductId = p.Id,
                Type = "adjustment",
                Delta = diff,
                Qty = Math.Abs(diff),
                Reason = "reconcile-stock",
                Note = "Reconciled product stock to batch quantity",
                Date = DateTime.UtcNow.Date
            });
            changed++;
        }
        if (apply && changed > 0) await _db.SaveChangesAsync(ct);
        return Ok(new { applied = apply, changed, productCount = products.Count, batchCount = batches.Count, diffs });
    }

    [HttpPost("reconcile-bill-payments")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> ReconcileBillPayments(CancellationToken ct)
    {
        // Recompute invoice PaidAmount from InvoicePayments
        var invoices = await _db.Invoices.Include(i => i.Payments).ToListAsync(ct);
        foreach (var inv in invoices)
        {
            var paid = inv.Payments.Sum(p => p.Amount);
            inv.PaidAmount = paid;
            inv.PaymentStatus = paid >= inv.Total ? "paid" : (paid > 0 ? "partial" : "unpaid");
        }
        await _db.SaveChangesAsync(ct);
        return Ok(new { reconciled = invoices.Count });
    }
}
