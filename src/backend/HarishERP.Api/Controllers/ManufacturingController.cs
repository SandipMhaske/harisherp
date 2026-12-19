using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Api.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/manufacturing")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("inventory")]
public sealed class ManufacturingController : ControllerBase
{
    private static readonly string[] WorkOrderStatuses = ["draft", "released", "in-progress", "completed", "cancelled"];
    private static readonly string[] OperationStatuses = ["pending", "running", "done"];
    private static readonly string[] SubcontractStatuses = ["draft", "sent", "received", "closed"];
    private readonly AppDbContext _db;
    public ManufacturingController(AppDbContext db) => _db = db;

    [HttpGet("boms")] public async Task<IActionResult> Boms(CancellationToken ct) => Ok(await _db.Boms.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("boms")]
    public async Task<IActionResult> CreateBom([FromBody] Bom req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "BOM name is required." });
        var bom = new Bom
        {
            Name = req.Name.Trim(),
            ProductId = req.ProductId,
            Version = string.IsNullOrWhiteSpace(req.Version) ? "1" : req.Version.Trim(),
            Active = req.Active,
            Notes = (req.Notes ?? "").Trim()
        };
        _db.Boms.Add(bom);
        await _db.SaveChangesAsync(ct);
        return Ok(bom);
    }

    [HttpGet("boms/{id:guid}/items")] public async Task<IActionResult> BomItems(Guid id, CancellationToken ct) => Ok(await _db.BomItems.Where(x => x.BomId == id).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("boms/{id:guid}/items")]
    public async Task<IActionResult> AddBomItem(Guid id, [FromBody] BomItem req, CancellationToken ct)
    {
        if (!await _db.Boms.AnyAsync(x => x.Id == id, ct)) return NotFound(new { error = "BOM not found." });
        if (req.ComponentProductId == Guid.Empty) return BadRequest(new { error = "Component product is required." });
        if (req.Qty <= 0) return BadRequest(new { error = "Component quantity must be greater than zero." });
        if (req.ScrapPercent is < 0 or > 100) return BadRequest(new { error = "Scrap percent must be between 0 and 100." });
        var item = new BomItem
        {
            BomId = id,
            ComponentProductId = req.ComponentProductId,
            Qty = Math.Round(req.Qty, 3),
            Uom = string.IsNullOrWhiteSpace(req.Uom) ? "Nos" : req.Uom.Trim(),
            ScrapPercent = Math.Round(req.ScrapPercent, 2)
        };
        _db.BomItems.Add(item);
        await _db.SaveChangesAsync(ct);
        return Ok(item);
    }

    [HttpGet("work-orders")] public async Task<IActionResult> WorkOrders(CancellationToken ct) => Ok(await _db.WorkOrders.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("work-orders")]
    public async Task<IActionResult> CreateWo([FromBody] WorkOrder req, CancellationToken ct)
    {
        if (req.BomId == Guid.Empty || req.ProductId == Guid.Empty)
            return BadRequest(new { error = "BOM and product are required." });
        if (req.QtyPlanned <= 0) return BadRequest(new { error = "Planned quantity must be greater than zero." });
        var status = (req.Status ?? "draft").Trim().ToLowerInvariant();
        if (!WorkOrderStatuses.Contains(status) || status == "completed")
            return BadRequest(new { error = "Status must be draft, released, in-progress or cancelled." });
        if (req.StartDate.HasValue && req.DueDate.HasValue && req.DueDate.Value.Date < req.StartDate.Value.Date)
            return BadRequest(new { error = "Due date must be on or after start date." });
        var wo = new WorkOrder
        {
            BomId = req.BomId,
            ProductId = req.ProductId,
            QtyPlanned = Math.Round(req.QtyPlanned, 3),
            Status = status,
            StartDate = req.StartDate?.Date,
            DueDate = req.DueDate?.Date,
            BranchId = req.BranchId
        };
        _db.WorkOrders.Add(wo);
        await _db.SaveChangesAsync(ct);
        return Ok(wo);
    }

    [HttpPost("work-orders/{id:guid}/status")]
    public async Task<IActionResult> WoStatus(Guid id, [FromBody] StatusReq req, CancellationToken ct)
    {
        var wo = await _db.WorkOrders.FindAsync([id], ct);
        if (wo is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!WorkOrderStatuses.Contains(status)) return BadRequest(new { error = "Unknown work order status." });
            if (wo.Status == "completed" && status != "completed")
                return BadRequest(new { error = "Completed work orders cannot be reopened." });
            wo.Status = status;
        }
        await _db.SaveChangesAsync(ct);
        return Ok(wo);
    }

    [HttpGet("work-orders/{id:guid}/operations")] public async Task<IActionResult> Operations(Guid id, CancellationToken ct) => Ok(await _db.WorkOrderOperations.Where(x => x.WorkOrderId == id).OrderBy(x => x.Sequence).ToListAsync(ct));

    [HttpPost("work-orders/{id:guid}/operations")]
    public async Task<IActionResult> AddOperation(Guid id, [FromBody] WorkOrderOperation req, CancellationToken ct)
    {
        if (!await _db.WorkOrders.AnyAsync(x => x.Id == id, ct)) return NotFound(new { error = "Work order not found." });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Operation name is required." });
        if (req.MinutesPlanned < 0 || req.MinutesActual < 0) return BadRequest(new { error = "Minutes cannot be negative." });
        if (req.Sequence < 0) return BadRequest(new { error = "Sequence cannot be negative." });
        var status = (req.Status ?? "pending").Trim().ToLowerInvariant();
        if (!OperationStatuses.Contains(status)) return BadRequest(new { error = "Operation status must be pending, running or done." });
        var op = new WorkOrderOperation
        {
            WorkOrderId = id,
            Name = req.Name.Trim(),
            Sequence = req.Sequence,
            Status = status,
            MinutesPlanned = Math.Round(req.MinutesPlanned, 2),
            MinutesActual = Math.Round(req.MinutesActual, 2)
        };
        _db.WorkOrderOperations.Add(op);
        await _db.SaveChangesAsync(ct);
        return Ok(op);
    }

    [HttpPost("work-orders/{id:guid}/operations/{opId:guid}/status")]
    public async Task<IActionResult> OperationStatus(Guid id, Guid opId, [FromBody] OperationStatusReq req, CancellationToken ct)
    {
        var op = await _db.WorkOrderOperations.FirstOrDefaultAsync(x => x.Id == opId && x.WorkOrderId == id, ct);
        if (op is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!OperationStatuses.Contains(status)) return BadRequest(new { error = "Operation status must be pending, running or done." });
            op.Status = status;
        }
        if (req.MinutesActual is not null) op.MinutesActual = Math.Max(0, req.MinutesActual.Value);
        await _db.SaveChangesAsync(ct);
        return Ok(op);
    }

    // Posting: issue components using FIFO/weighted cost, then receive the finished good at the summed component cost.
    [HttpPost("work-orders/{id:guid}/complete")]
    public async Task<IActionResult> CompleteWo(Guid id, CancellationToken ct)
    {
        var wo = await _db.WorkOrders.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (wo is null) return NotFound();
        if (wo.Status == "completed") return Ok(wo);
        if (wo.Status == "cancelled") return BadRequest(new { error = "Cancelled work orders cannot be completed." });
        if (wo.QtyPlanned <= 0) return BadRequest(new { error = "Planned quantity must be greater than zero." });
        var bomItems = await _db.BomItems.Where(x => x.BomId == wo.BomId).ToListAsync(ct);
        var productIds = bomItems.Select(x => x.ComponentProductId).Append(wo.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var materialCost = 0m;
        foreach (var item in bomItems)
        {
            if (!products.TryGetValue(item.ComponentProductId, out var comp)) continue;
            var qty = Math.Round(item.Qty * wo.QtyPlanned * (1 + (item.ScrapPercent / 100m)), 3);
            var consumed = await InventoryCosting.ConsumeAsync(_db, comp, qty, ct);
            comp.Stock = Math.Round(comp.Stock - qty, 3);
            materialCost += consumed.TotalCost;
            _db.StockMoves.Add(new StockMove { ProductId = comp.Id, Type = "adjustment", Delta = -qty, Qty = qty, Reason = "wo-issue", Note = wo.Id.ToString(), Date = DateTime.UtcNow.Date, UnitCost = consumed.UnitCost, TotalCost = consumed.TotalCost });
        }
        if (products.TryGetValue(wo.ProductId, out var fg))
        {
            var qty = wo.QtyPlanned;
            var unitCost = qty > 0 ? Math.Round(materialCost / qty, 4) : 0;
            InventoryCosting.ApplyPurchase(fg, qty, unitCost);
            InventoryCosting.AddLayer(_db, fg, qty, unitCost, "manufacturing", wo.Id.ToString(), DateTime.UtcNow);
            _db.StockMoves.Add(new StockMove { ProductId = fg.Id, Type = "adjustment", Delta = qty, Qty = qty, Reason = "wo-receipt", Note = wo.Id.ToString(), Date = DateTime.UtcNow.Date, UnitCost = unitCost, TotalCost = Math.Round(qty * unitCost, 4) });
            wo.QtyProduced = qty;
        }
        wo.Status = "completed";
        await _db.SaveChangesAsync(ct);
        return Ok(wo);
    }

    [HttpGet("subcontracts")] public async Task<IActionResult> Subs(CancellationToken ct) => Ok(await _db.SubcontractOrders.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("subcontracts")]
    public async Task<IActionResult> CreateSub([FromBody] SubcontractOrder req, CancellationToken ct)
    {
        if (req.WorkOrderId == Guid.Empty) return BadRequest(new { error = "Work order is required." });
        if (string.IsNullOrWhiteSpace(req.SupplierName)) return BadRequest(new { error = "Supplier name is required." });
        if (req.Qty <= 0) return BadRequest(new { error = "Quantity must be greater than zero." });
        if (req.Rate < 0) return BadRequest(new { error = "Rate cannot be negative." });
        var status = (req.Status ?? "draft").Trim().ToLowerInvariant();
        if (!SubcontractStatuses.Contains(status)) return BadRequest(new { error = "Status must be draft, sent, received or closed." });
        var sub = new SubcontractOrder
        {
            WorkOrderId = req.WorkOrderId,
            SupplierName = req.SupplierName.Trim(),
            Status = status,
            Qty = Math.Round(req.Qty, 3),
            Rate = Math.Round(req.Rate, 2),
            DueDate = req.DueDate?.Date
        };
        _db.SubcontractOrders.Add(sub);
        await _db.SaveChangesAsync(ct);
        return Ok(sub);
    }

    public sealed record StatusReq(string? Status);
    public sealed record OperationStatusReq(string? Status, decimal? MinutesActual = null);
}
