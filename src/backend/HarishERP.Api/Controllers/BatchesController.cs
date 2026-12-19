using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/batches")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("batches")]
public sealed class BatchesController : ControllerBase
{
    private readonly AppDbContext _db;
    public BatchesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<ProductBatchDto>>> List([FromQuery] Guid? productId, CancellationToken ct)
    {
        var q = _db.ProductBatches.AsQueryable();
        if (productId.HasValue) q = q.Where(b => b.ProductId == productId.Value);
        var batches = await q.OrderByDescending(b => b.CreatedAtUtc).ToListAsync(ct);
        return Ok(batches.Select(ToDto).ToList());
    }

    // Minimal batch ledger: allocations/moves referencing this batch.
    [HttpGet("{id:guid}/ledger")]
    public async Task<ActionResult<object>> Ledger(Guid id, CancellationToken ct)
    {
        var b = await _db.ProductBatches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound(new { error = "Batch not found" });
        var invs = await _db.Invoices.Include(i => i.Items)
            .Where(i => i.Items.Any(it => it.BatchAllocationsJson.Contains(id.ToString())))
            .OrderByDescending(i => i.InvoiceDate).Take(200).ToListAsync(ct);
        var lines = invs.SelectMany(i => i.Items.Where(it => it.ProductId == b.ProductId && (it.BatchAllocationsJson ?? "").Contains(id.ToString()))
            .Select(it => new { invoiceId = i.Id, invoiceNumber = i.InvoiceNumber, invoiceType = i.InvoiceType, date = i.InvoiceDate, qty = it.Quantity, allocations = it.BatchAllocationsJson }))
            .ToList();
        return Ok(new { batch = ToDto(b), lines });
    }

    /// <summary>Preview FEFO allocation for a sale quantity (earliest expiry first).</summary>
    [HttpGet("fefo")]
    public async Task<ActionResult<object>> Fefo([FromQuery] Guid productId, [FromQuery] decimal qty, CancellationToken ct)
    {
        var batches = await _db.ProductBatches.Where(b => b.ProductId == productId).ToListAsync(ct);
        var result = FefoAllocator.Allocate(batches.Select(ToInput), qty);
        return Ok(new { productId, qty, allocations = result.Allocations, shortfall = result.Shortfall });
    }

    /// <summary>Allocate FEFO and deduct the batch + product quantities now (manual consumption).</summary>
    [HttpPost("fefo/consume")]
    public async Task<ActionResult<object>> ConsumeFefo([FromBody] ConsumeFefoRequest req, CancellationToken ct)
    {
        if (req.Qty <= 0) return BadRequest(new { error = "qty must be > 0" });
        var product = await _db.Products.FindAsync(new object[] { req.ProductId }, ct);
        if (product is null) return NotFound(new { error = "Product not found" });
        var batches = await _db.ProductBatches.Where(b => b.ProductId == req.ProductId).ToListAsync(ct);
        var inputs = batches.Select(ToInput).ToList();
        var result = FefoAllocator.Allocate(inputs, req.Qty);
        var errors = FefoAllocator.Validate(result.Allocations, inputs, req.MinShelfDays);
        if (errors.Count > 0) return BadRequest(new { errors });

        foreach (var a in result.Allocations)
        {
            var batch = batches.First(b => b.Id == a.BatchId);
            batch.AvailableQty = Math.Round(batch.AvailableQty - a.Qty, 3);
        }
        product.Stock = Math.Round(product.Stock - req.Qty, 3);
        var consumed = await InventoryCosting.ConsumeAsync(_db, product, req.Qty, ct);
        _db.StockMoves.Add(new StockMove
        {
            ProductId = product.Id, Type = "adjustment", Delta = -req.Qty, Qty = req.Qty,
            Reason = "fefo", Note = "FEFO manual consumption", Date = DateTime.UtcNow.Date,
            UnitCost = consumed.UnitCost, TotalCost = consumed.TotalCost
        });
        await _db.SaveChangesAsync(ct);
        return Ok(new { allocations = result.Allocations, shortfall = result.Shortfall });
    }

    [HttpPost]
    public async Task<ActionResult<ProductBatchDto>> Create([FromBody] CreateProductBatchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.BatchNumber)) return BadRequest(new { error = "BatchNumber required" });
        var err = Validate(req.ManufacturingDate, req.ExpiryDate, req.Quantity, req.AvailableQty, req.PurchaseRate, req.Mrp, req.SellingPrice);
        if (err is not null) return BadRequest(new { error = err });
        var b = new ProductBatch
        {
            ProductId = req.ProductId,
            BatchNumber = req.BatchNumber.Trim(),
            ManufacturingDate = req.ManufacturingDate,
            ExpiryDate = req.ExpiryDate,
            SupplierName = req.SupplierName ?? "",
            SupplierGstin = req.SupplierGstin ?? "",
            PurchaseId = req.PurchaseId ?? "",
            Quantity = req.Quantity,
            AvailableQty = req.AvailableQty == 0 ? req.Quantity : req.AvailableQty,
            PurchaseRate = req.PurchaseRate,
            Mrp = req.Mrp,
            SellingPrice = req.SellingPrice
        };
        _db.ProductBatches.Add(b);
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(b));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<object>> Update(Guid id, [FromBody] UpdateProductBatchRequest req, CancellationToken ct)
    {
        var b = await _db.ProductBatches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound(new { error = "Batch not found" });
        var mfg = req.ManufacturingDate ?? b.ManufacturingDate;
        var exp = req.ExpiryDate ?? b.ExpiryDate;
        var err = Validate(mfg, exp, req.Quantity ?? b.Quantity, req.AvailableQty ?? b.AvailableQty,
            req.PurchaseRate ?? b.PurchaseRate, req.Mrp ?? b.Mrp, req.SellingPrice ?? b.SellingPrice);
        if (err is not null) return BadRequest(new { error = err });
        if (req.BatchNumber is not null) b.BatchNumber = req.BatchNumber.Trim();
        b.ManufacturingDate = mfg;
        b.ExpiryDate = exp;
        if (req.SupplierName is not null) b.SupplierName = req.SupplierName;
        if (req.SupplierGstin is not null) b.SupplierGstin = req.SupplierGstin;
        if (req.PurchaseId is not null) b.PurchaseId = req.PurchaseId;
        if (req.Quantity.HasValue) b.Quantity = req.Quantity.Value;
        if (req.AvailableQty.HasValue) b.AvailableQty = Math.Max(0, req.AvailableQty.Value);
        if (req.PurchaseRate.HasValue) b.PurchaseRate = req.PurchaseRate.Value;
        if (req.Mrp.HasValue) b.Mrp = req.Mrp.Value;
        if (req.SellingPrice.HasValue) b.SellingPrice = req.SellingPrice.Value;
        if (req.Blocked.HasValue) b.Blocked = req.Blocked.Value;
        if (req.Quarantined.HasValue) b.Quarantined = req.Quarantined.Value;
        if (req.Status is not null) b.Status = req.Status;
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<ActionResult<object>> Delete(Guid id, CancellationToken ct)
    {
        var b = await _db.ProductBatches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound(new { error = "Batch not found" });
        if (b.AvailableQty > 0) return Conflict(new { error = "Batch still holds stock — write it off or move it first" });
        _db.ProductBatches.Remove(b);
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }

    [HttpPost("{id:guid}/action")]
    public async Task<ActionResult<object>> Action(Guid id, [FromBody] BatchActionRequest req, CancellationToken ct)
    {
        var b = await _db.ProductBatches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound(new { error = "Batch not found" });

        // Legacy quirk: quarantine and damage require a qty, but only write-off and
        // supplier-return actually move stock; keep it so callers behave the same.
        var sized = req.Action is "write-off" or "supplier-return" or "quarantine" or "damage";
        var q = Math.Max(0, req.Qty);
        var avail = Math.Max(0, b.AvailableQty);
        if (sized && !(q > 0)) return BadRequest(new { error = "qty must be > 0" });
        if (sized && q > avail + 1e-9m) return BadRequest(new { error = $"only {avail} available in this batch" });

        switch (req.Action)
        {
            case "block": b.Blocked = true; break;
            case "unblock": b.Blocked = false; break;
            case "quarantine": b.Quarantined = true; break;
            case "release": b.Quarantined = false; break;
            case "write-off":
            case "damage":
                b.AvailableQty = Math.Round(avail - q, 3);
                b.WrittenOffQty = Math.Round(b.WrittenOffQty + q, 3);
                b.Status = "write-off";
                break;
            case "supplier-return":
                b.AvailableQty = Math.Round(avail - q, 3);
                b.ReturnedQty = Math.Round(b.ReturnedQty + q, 3);
                b.Status = "supplier-return";
                break;
            default: return BadRequest(new { error = "unknown action" });
        }
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }

    private static string? Validate(DateTime? mfg, DateTime? exp, params decimal[] amounts)
        => amounts.Any(a => a < 0) ? "quantities and rates must be non-negative"
        : exp.HasValue && mfg.HasValue && exp.Value < mfg.Value ? "expiryDate cannot be before manufacturingDate"
        : null;

    private static FefoAllocator.BatchInput ToInput(ProductBatch b) =>
        new(b.Id, b.BatchNumber, b.ExpiryDate, b.AvailableQty, b.Blocked, b.Quarantined);

    private static ProductBatchDto ToDto(ProductBatch b) => new(
        b.Id, b.ProductId, b.BatchNumber, b.ManufacturingDate, b.ExpiryDate, b.SupplierName, b.SupplierGstin, b.PurchaseId,
        b.Quantity, b.AvailableQty, b.ReturnedQty, b.WrittenOffQty, b.PurchaseRate, b.Mrp, b.SellingPrice, b.Blocked, b.Quarantined, b.Status);
}

public sealed class ConsumeFefoRequest
{
    public Guid ProductId { get; set; }
    public decimal Qty { get; set; }
    public int MinShelfDays { get; set; }
}
