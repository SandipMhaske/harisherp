using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/inventory-ops")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("inventory")]
public sealed class InventoryOpsController : ControllerBase
{
    private static readonly string[] SchemeTypes = ["buy-x-get-y", "discount-percent", "flat"];
    private readonly AppDbContext _db;
    public InventoryOpsController(AppDbContext db) => _db = db;

    [HttpGet("schemes")]
    public async Task<IActionResult> Schemes(CancellationToken ct) => Ok(await _db.PricingSchemes.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("schemes")]
    public async Task<IActionResult> UpsertScheme([FromBody] PricingScheme req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var schemeType = (req.SchemeType ?? "buy-x-get-y").Trim().ToLowerInvariant();
        if (!SchemeTypes.Contains(schemeType)) return BadRequest(new { error = "Scheme type must be buy-x-get-y, discount-percent or flat." });
        if (req.BuyQty < 0 || req.FreeQty < 0) return BadRequest(new { error = "Quantities cannot be negative." });
        if (req.DiscountPercent is < 0 or > 100) return BadRequest(new { error = "Discount percent must be between 0 and 100." });
        if (schemeType == "buy-x-get-y" && req.BuyQty <= 0) return BadRequest(new { error = "Buy quantity must be greater than zero." });
        if (req.ValidFrom.HasValue && req.ValidTo.HasValue && req.ValidTo.Value.Date < req.ValidFrom.Value.Date)
            return BadRequest(new { error = "Valid to date must be on or after valid from date." });
        if (req.ProductId.HasValue && !await _db.Products.AnyAsync(p => p.Id == req.ProductId.Value, ct))
            return BadRequest(new { error = "Product not found." });

        var row = req.Id == Guid.Empty ? null : await _db.PricingSchemes.FindAsync([req.Id], ct);
        if (row is null)
        {
            row = new PricingScheme
            {
                Name = req.Name.Trim(),
                SchemeType = schemeType,
                ProductId = req.ProductId,
                BuyQty = Math.Round(req.BuyQty, 3),
                FreeQty = Math.Round(req.FreeQty, 3),
                DiscountPercent = Math.Round(req.DiscountPercent, 2),
                ValidFrom = req.ValidFrom?.Date,
                ValidTo = req.ValidTo?.Date,
                Active = req.Active
            };
            _db.PricingSchemes.Add(row);
        }
        else
        {
            row.Name = req.Name.Trim();
            row.SchemeType = schemeType;
            row.ProductId = req.ProductId;
            row.BuyQty = Math.Round(req.BuyQty, 3);
            row.FreeQty = Math.Round(req.FreeQty, 3);
            row.DiscountPercent = Math.Round(req.DiscountPercent, 2);
            row.ValidFrom = req.ValidFrom?.Date;
            row.ValidTo = req.ValidTo?.Date;
            row.Active = req.Active;
        }
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [HttpDelete("schemes/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeleteScheme(Guid id, CancellationToken ct)
    {
        var row = await _db.PricingSchemes.FindAsync([id], ct);
        if (row is null) return NotFound();
        _db.PricingSchemes.Remove(row);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("layers")]
    public async Task<IActionResult> Layers([FromQuery] Guid? productId, CancellationToken ct)
    {
        var q = _db.InventoryCostLayers.AsQueryable();
        if (productId.HasValue) q = q.Where(x => x.ProductId == productId.Value);
        return Ok(await q.OrderByDescending(x => x.ReceivedOn).ThenByDescending(x => x.CreatedAtUtc).Take(500).ToListAsync(ct));
    }

    [HttpGet("valuation")]
    public async Task<IActionResult> Valuation(CancellationToken ct)
    {
        var products = await _db.Products.OrderBy(p => p.Name).ToListAsync(ct);
        var layers = await _db.InventoryCostLayers.Where(l => l.QtyRemaining > 0).ToListAsync(ct);
        var rows = products.Select(p =>
        {
            var own = layers.Where(l => l.ProductId == p.Id).ToList();
            var layerQty = own.Sum(l => l.QtyRemaining);
            var layerValue = own.Sum(l => l.QtyRemaining * l.UnitCost);
            return new
            {
                productId = p.Id, name = p.Name, sku = p.Hsn, stock = p.Stock, method = p.ValuationMethod,
                averageCost = p.AverageCost, bookValue = Math.Round(p.Stock * p.AverageCost, 4),
                layerQty, layerValue = Math.Round(layerValue, 4)
            };
        }).ToList();
        return Ok(new { totalBookValue = rows.Sum(r => r.bookValue), rows });
    }

    [HttpGet("serials")]
    public async Task<IActionResult> Serials([FromQuery] Guid? productId, [FromQuery] string? status, CancellationToken ct)
    {
        var q = _db.ProductSerials.AsQueryable();
        if (productId.HasValue) q = q.Where(s => s.ProductId == productId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(s => s.Status == status);
        return Ok(await q.OrderByDescending(s => s.CreatedAtUtc).Take(500).ToListAsync(ct));
    }

    [HttpPost("serials")]
    public async Task<IActionResult> AddSerial([FromBody] ProductSerial req, CancellationToken ct)
    {
        if (req.ProductId == Guid.Empty || string.IsNullOrWhiteSpace(req.SerialNumber))
            return BadRequest(new { error = "productId and serialNumber required" });
        if (!await _db.Products.AnyAsync(p => p.Id == req.ProductId, ct))
            return BadRequest(new { error = "Product not found." });
        var serial = req.SerialNumber.Trim();
        if (await _db.ProductSerials.AnyAsync(s => s.ProductId == req.ProductId && s.SerialNumber == serial, ct))
            return Conflict(new { error = "Serial already exists", existing = new[] { serial } });
        var row = new ProductSerial
        {
            ProductId = req.ProductId,
            BatchId = req.BatchId,
            PurchaseId = req.PurchaseId,
            SerialNumber = serial,
            Status = "available"
        };
        _db.ProductSerials.Add(row);
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    // Minimal purchase/stock assign: create available serial rows.
    [HttpPost("serials/assign")]
    public async Task<IActionResult> AssignSerials([FromBody] AssignSerialsReq req, CancellationToken ct)
    {
        if (req.ProductId == Guid.Empty) return BadRequest(new { error = "productId required" });
        if (!await _db.Products.AnyAsync(p => p.Id == req.ProductId, ct))
            return BadRequest(new { error = "Product not found." });
        var sns = (req.SerialNumbers ?? "").Split(new[] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sns.Count == 0) return BadRequest(new { error = "serialNumbers required" });
        var existing = await _db.ProductSerials.Where(s => s.ProductId == req.ProductId && sns.Contains(s.SerialNumber)).Select(s => s.SerialNumber).ToListAsync(ct);
        if (existing.Count > 0) return Conflict(new { error = "Serial already exists", existing });
        foreach (var sn in sns)
            _db.ProductSerials.Add(new ProductSerial { ProductId = req.ProductId, BatchId = req.BatchId, PurchaseId = req.PurchaseId, SerialNumber = sn, Status = "available" });
        await _db.SaveChangesAsync(ct);
        return Ok(new { added = sns.Count });
    }

    public sealed record AssignSerialsReq(Guid ProductId, Guid? BatchId, Guid? PurchaseId, string? SerialNumbers);
}
