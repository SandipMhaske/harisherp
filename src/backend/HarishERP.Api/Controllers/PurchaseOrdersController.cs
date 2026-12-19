using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Application.Common;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/purchase-orders")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("purchases")]
public sealed class PurchaseOrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    public PurchaseOrdersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseOrder>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var total = await _db.PurchaseOrders.CountAsync(ct);
        var items = await _db.PurchaseOrders.Include(o => o.Items)
            .OrderByDescending(o => o.OrderDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<PurchaseOrder> { Items = items, TotalCount = total, Page = page, PageSize = pageSize });
    }

    /// <summary>Minimal reorder->PO helper: creates a draft PO for one low-stock product (qty = suggested).</summary>
    [HttpPost("reorder")]
    public async Task<IActionResult> CreateReorder([FromBody] ReorderReq req, CancellationToken ct)
    {
        var p = await _db.Products.FirstOrDefaultAsync(x => x.Id == req.ProductId, ct);
        if (p is null) return NotFound(new { error = "Product not found" });
        var qty = req.Qty > 0 ? req.Qty : (p.ReorderQty > 0 ? p.ReorderQty : Math.Max(0, p.MinStock - p.Stock));
        if (qty <= 0) return BadRequest(new { error = "No reorder qty (set MinStock/ReorderQty or pass qty)" });
        var po = new PurchaseOrder { OrderDate = DateTime.UtcNow.Date, Status = "draft", SupplierName = req.SupplierName ?? "", Note = "Reorder suggestion" };
        po.Items.Add(new PurchaseOrderItem { ProductId = p.Id, Name = p.Name, Hsn = p.Hsn ?? "", Quantity = qty, Rate = p.PurchasePrice > 0 ? p.PurchasePrice : p.Rate, TaxPercent = p.TaxPercent });
        ApplyTotals(po);
        po.PurchaseOrderNumber = string.IsNullOrWhiteSpace(req.PurchaseOrderNumber) ? $"PO-{DateTime.UtcNow:yyyyMMddHHmmss}" : req.PurchaseOrderNumber;
        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync(ct);
        return Ok(po);
    }

    /// <summary>Minimal bulk reorder: one draft PO containing all low-stock products.</summary>
    [HttpPost("reorder-all")]
    public async Task<IActionResult> CreateReorderAll([FromBody] BulkReorderReq? req, CancellationToken ct)
    {
        var products = await _db.Products.Where(p => p.MinStock > 0 && p.Stock <= p.MinStock).OrderBy(p => p.Name).ToListAsync(ct);
        if (products.Count == 0) return BadRequest(new { error = "No low-stock products" });
        var po = new PurchaseOrder { OrderDate = DateTime.UtcNow.Date, Status = "draft", SupplierName = req?.SupplierName ?? "", Note = "Bulk reorder suggestion" };
        foreach (var p in products)
        {
            var qty = p.ReorderQty > 0 ? p.ReorderQty : Math.Max(0, p.MinStock - p.Stock);
            if (qty <= 0) continue;
            po.Items.Add(new PurchaseOrderItem { ProductId = p.Id, Name = p.Name, Hsn = p.Hsn ?? "", Quantity = qty, Rate = p.PurchasePrice > 0 ? p.PurchasePrice : p.Rate, TaxPercent = p.TaxPercent });
        }
        if (po.Items.Count == 0) return BadRequest(new { error = "No reorder qty calculated" });
        ApplyTotals(po);
        po.PurchaseOrderNumber = $"PO-{DateTime.UtcNow:yyyyMMddHHmmss}";
        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync(ct);
        return Ok(po);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var o = await _db.PurchaseOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);
        return o is null ? NotFound() : Ok(o);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderRequest req, CancellationToken ct)
    {
        if (ValidateItems(req.Items) is { } error)
            return BadRequest(new { error });
        var o = new PurchaseOrder
        {
            PurchaseOrderNumber = string.IsNullOrWhiteSpace(req.PurchaseOrderNumber) ? $"PO-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}" : req.PurchaseOrderNumber!,
            OrderDate = req.OrderDate ?? DateTime.UtcNow.Date,
            ExpectedDate = req.ExpectedDate,
            SupplierName = req.SupplierName ?? "",
            SupplierAddress = req.SupplierAddress ?? "",
            SupplierGstin = req.SupplierGstin ?? "",
            Status = req.Status is "cancelled" ? "cancelled" : "open",
            ApplyRoundOff = req.ApplyRoundOff,
            PricesIncludeTax = req.PricesIncludeTax,
            Interstate = req.Interstate,
            Note = req.Note ?? ""
        };
        foreach (var i in req.Items ?? new())
        {
            o.Items.Add(new PurchaseOrderItem
            {
                ProductId = i.ProductId,
                Name = i.Name,
                Hsn = i.Hsn ?? "",
                Quantity = i.Quantity,
                Rate = i.Rate,
                TaxPercent = i.TaxPercent,
                CessPercent = i.CessPercent
            });
        }
        ApplyTotals(o);
        _db.PurchaseOrders.Add(o);
        await _db.SaveChangesAsync(ct);
        return Ok(o);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePurchaseOrderRequest req, CancellationToken ct)
    {
        var o = await _db.PurchaseOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);
        if (o is null) return NotFound();
        if (o.Status is "billed" or "paid") return BadRequest(new { error = "Cannot edit a billed/paid order" });
        if (req.Note is not null) o.Note = req.Note;
        if (req.Status is not null) o.Status = req.Status == "cancelled" ? "cancelled" : o.Status;
        await _db.SaveChangesAsync(ct);
        return Ok(o);
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var o = await _db.PurchaseOrders.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (o is null) return NotFound();
        if (o.Status is "billed" or "paid") return BadRequest(new { error = "Cannot delete a billed/paid order" });
        _db.PurchaseOrders.Remove(o);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Receive all remaining quantity, increase product stock, record stock moves and cost layers.</summary>
    [HttpPost("{id:guid}/receive")]
    public Task<IActionResult> Receive(Guid id, CancellationToken ct) => ReceiveCore(id, null, ct);

    /// <summary>Receive with optional serial numbers per product line. Blank tracked serials are auto-generated.</summary>
    [HttpPost("{id:guid}/receive-serials")]
    public Task<IActionResult> ReceiveWithSerials(Guid id, [FromBody] ReceiveSerialsRequest req, CancellationToken ct)
        => ReceiveCore(id, req, ct);

    private async Task<IActionResult> ReceiveCore(Guid id, ReceiveSerialsRequest? req, CancellationToken ct)
    {
        var o = await _db.PurchaseOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);
        if (o is null) return NotFound();
        if (o.Status is "cancelled" or "billed" or "paid") return BadRequest(new { error = "Cannot receive a cancelled/billed/paid order" });

        var supplied = (req?.Lines ?? new List<ReceiveSerialLine>())
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => g.SelectMany(x => x.SerialNumbers ?? new List<string>())
                .Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

        var productIds = o.Items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = productIds.Count == 0 ? new Dictionary<Guid, Product>() : await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var i in o.Items)
        {
            var remaining = Math.Max(0m, i.Quantity - i.ReceivedQuantity);
            if (remaining <= 0) continue;
            i.ReceivedQuantity += remaining;
            if (!i.ProductId.HasValue || !products.TryGetValue(i.ProductId.Value, out var p)) continue;
            InventoryCosting.ApplyPurchase(p, remaining, i.Rate);
            var layer = InventoryCosting.AddLayer(_db, p, remaining, i.Rate, "purchase", o.PurchaseOrderNumber, o.OrderDate);
            _db.StockMoves.Add(new StockMove { ProductId = p.Id, Type = "adjustment", Delta = remaining, Qty = remaining, Reason = "purchase-order-receive", Note = o.PurchaseOrderNumber, Date = DateTime.UtcNow.Date, UnitCost = layer.UnitCost, TotalCost = Math.Round(remaining * layer.UnitCost, 4) });

            if (p.TrackSerial)
            {
                var count = (int)Math.Floor(remaining);
                if (count <= 0) continue;
                var wanted = supplied.TryGetValue(p.Id, out var sns) ? sns : new List<string>();
                var serials = wanted.Count > 0
                    ? wanted
                    : Enumerable.Range(1, count).Select(n => $"{o.PurchaseOrderNumber}-{p.Id.ToString("N")[..6]}-{n}").ToList();
                if (serials.Count != count)
                    return BadRequest(new { error = $"Serial count must match received qty for {p.Name} ({count})" });
                var existing = await _db.ProductSerials.Where(s => s.ProductId == p.Id && serials.Contains(s.SerialNumber)).Select(s => s.SerialNumber).ToListAsync(ct);
                if (existing.Count > 0) return Conflict(new { error = "Serial already exists", existing });
                foreach (var sn in serials)
                    _db.ProductSerials.Add(new ProductSerial { ProductId = p.Id, PurchaseId = o.Id, SerialNumber = sn, Status = "available" });
            }
        }
        o.Status = "received";
        await _db.SaveChangesAsync(ct);
        return Ok(o);
    }

    /// <summary>Convert a received order into a bill (`Purchase`) using shared `PurchaseCalculator` + purchase journal.</summary>
    [HttpPost("{id:guid}/convert")]
    public async Task<IActionResult> Convert(Guid id, CancellationToken ct)
    {
        var o = await _db.PurchaseOrders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);
        if (o is null) return NotFound();
        if (o.Status == "cancelled") return BadRequest(new { error = "Cancelled order cannot be billed" });
        if (o.Status is "billed" or "paid") return Conflict(new { error = "Order already billed" });
        if (o.Status != "received") return BadRequest(new { error = "Receive the order before billing" });

        var p = new Purchase
        {
            Date = DateTime.UtcNow.Date,
            SupplierName = o.SupplierName,
            SupplierAddress = o.SupplierAddress,
            SupplierGstin = o.SupplierGstin,
            InvoiceNumber = o.PurchaseOrderNumber,
            ApplyRoundOff = o.ApplyRoundOff,
            PricesIncludeTax = o.PricesIncludeTax,
            Interstate = o.Interstate,
            PaymentStatus = "Unpaid",
            Note = string.IsNullOrWhiteSpace(o.Note) ? $"From {o.PurchaseOrderNumber}" : o.Note
        };
        foreach (var i in o.Items)
            p.Items.Add(new PurchaseItem { Name = i.Name, Hsn = i.Hsn, Quantity = i.Quantity, Rate = i.Rate, TaxPercent = i.TaxPercent, CessPercent = i.CessPercent });

        var totals = PurchaseCalculator.Compute(p.Items.Select(i => (i.Quantity, i.Rate, i.TaxPercent, i.CessPercent)), p.ApplyRoundOff, p.PricesIncludeTax);
        p.TaxableAmount = totals.Taxable;
        p.TotalTax = totals.Tax + totals.Cess;
        p.TotalAmount = totals.FinalTotal;
        p.RoundOff = totals.RoundOff;

        _db.Purchases.Add(p);
        await JournalPosting.PostOrReplace(_db, JournalPosting.BuildPurchase(p), ct);
        o.Status = "billed";
        o.PurchaseId = p.Id;
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction("Get", "Purchases", new { id = p.Id }, p);
    }

    private static string? ValidateItems(IEnumerable<CreatePurchaseOrderItemRequest>? items)
    {
        foreach (var it in items ?? [])
        {
            if (it.Quantity <= 0) return "Item quantity must be greater than zero.";
            if (it.Rate < 0) return "Item rate cannot be negative.";
            if (it.TaxPercent is < 0 or > 100) return "Item tax percent must be between 0 and 100.";
            if (it.CessPercent is < 0 or > 100) return "Item cess percent must be between 0 and 100.";
        }
        return null;
    }

    private static void ApplyTotals(PurchaseOrder o)
    {
        var totals = PurchaseCalculator.Compute(o.Items.Select(i => (i.Quantity, i.Rate, i.TaxPercent, i.CessPercent)), o.ApplyRoundOff, o.PricesIncludeTax);
        o.TaxableAmount = totals.Taxable;
        o.TotalTax = totals.Tax + totals.Cess;
        o.TotalAmount = totals.FinalTotal;
        o.RoundOff = totals.RoundOff;
    }
}

public sealed record CreatePurchaseOrderItemRequest(Guid? ProductId = null, string Name = "", string? Hsn = null, decimal Quantity = 0, decimal Rate = 0, decimal TaxPercent = 0, decimal CessPercent = 0);

public sealed record CreatePurchaseOrderRequest(
    string? PurchaseOrderNumber = null,
    DateTime? OrderDate = null,
    DateTime? ExpectedDate = null,
    string? SupplierName = null,
    string? SupplierAddress = null,
    string? SupplierGstin = null,
    string? Status = null,
    bool ApplyRoundOff = false,
    bool PricesIncludeTax = false,
    bool Interstate = false,
    string? Note = null,
    List<CreatePurchaseOrderItemRequest>? Items = null);

public sealed record UpdatePurchaseOrderRequest(string? Status = null, string? Note = null);
public sealed record ReorderReq(Guid ProductId, decimal Qty = 0, string? SupplierName = null, string? PurchaseOrderNumber = null);
public sealed record BulkReorderReq(string? SupplierName = null);
public sealed record ReceiveSerialLine(Guid ProductId, List<string>? SerialNumbers = null);
public sealed record ReceiveSerialsRequest(List<ReceiveSerialLine>? Lines = null);
