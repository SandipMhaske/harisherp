using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("billing")]
public sealed class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly InvoicesController _invoices;
    public OrdersController(AppDbContext db, InvoicesController invoices) { _db = db; _invoices = invoices; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<SalesOrderDto>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] Guid? clientId = null, [FromQuery] string? status = null, [FromQuery] string? q = null, CancellationToken ct = default)
    {
        var query = _db.SalesOrders.AsQueryable();
        if (clientId.HasValue) query = query.Where(o => o.ClientId == clientId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderNumber.Contains(term) || o.ClientNameSnapshot.Contains(term) || o.Note.Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.Include(o => o.Items).OrderByDescending(o => o.OrderDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<SalesOrderDto> { Items = items.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpGet("summary")]
    public async Task<ActionResult> Summary(CancellationToken ct)
    {
        var q = _db.SalesOrders.AsNoTracking();
        var counts = await q.GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int CountOf(string s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;
        var pendingValue = await q.Where(o => o.Status == "open" || o.Status == "confirmed")
            .SumAsync(o => (decimal?)o.Total, ct) ?? 0m;
        return Ok(new
        {
            open = CountOf("open"),
            confirmed = CountOf("confirmed"),
            converted = CountOf("converted"),
            cancelled = CountOf("cancelled"),
            total = counts.Sum(c => c.Count),
            pendingValue
        });
    }

    private static readonly string[] OrderStatuses = ["open", "confirmed", "converted", "cancelled"];

    [HttpPost]
    public async Task<ActionResult<SalesOrderDto>> Create([FromBody] CreateSalesOrderRequest req, CancellationToken ct)
    {
        var status = (req.Status ?? "open").Trim().ToLowerInvariant();
        if (!OrderStatuses.Contains(status) || status == "converted")
            return BadRequest(new { error = "Status must be open, confirmed or cancelled." });
        var items = req.Items ?? [];
        if (items.Count == 0) return BadRequest(new { error = "At least one order item is required." });

        Client? client = null;
        if (req.ClientId.HasValue)
        {
            client = await _db.Clients.FirstOrDefaultAsync(c => c.Id == req.ClientId.Value, ct);
            if (client is null) return BadRequest(new { error = "Client not found." });
        }
        var clientName = (client?.Name ?? req.ClientName ?? "").Trim();
        if (clientName.Length == 0) return BadRequest(new { error = "Client name or client id is required." });

        var productIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != productIds.Count) return BadRequest(new { error = "One or more products were not found." });

        var o = new SalesOrder
        {
            OrderNumber = string.IsNullOrWhiteSpace(req.OrderNumber) ? $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}" : req.OrderNumber.Trim(),
            ClientId = req.ClientId,
            ClientNameSnapshot = clientName,
            OrderDate = (req.OrderDate ?? DateTime.UtcNow.Date).Date,
            Status = status,
            Note = (req.Note ?? "").Trim()
        };
        foreach (var it in items)
        {
            if (it.Quantity <= 0) return BadRequest(new { error = "Item quantity must be greater than zero." });
            if (it.Rate < 0) return BadRequest(new { error = "Item rate cannot be negative." });
            if (it.TaxPercent is < 0 or > 100) return BadRequest(new { error = "Item tax percent must be between 0 and 100." });
            var snapshot = it.ProductId.HasValue ? products[it.ProductId.Value].Name : (it.ProductName ?? "").Trim();
            if (snapshot.Length == 0) return BadRequest(new { error = "Each item needs a product or product name." });
            var lineTotal = Math.Round(it.Quantity * it.Rate, 2);
            o.Items.Add(new SalesOrderItem { ProductId = it.ProductId, ProductNameSnapshot = snapshot, Quantity = Math.Round(it.Quantity, 3), Rate = Math.Round(it.Rate, 2), TaxPercent = Math.Round(it.TaxPercent, 2), LineTotal = lineTotal });
            o.Total += lineTotal;
        }
        _db.SalesOrders.Add(o);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), null, ToDto(o));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SalesOrderDto>> Update(Guid id, [FromBody] CreateSalesOrderRequest req, CancellationToken ct)
    {
        var o = await _db.SalesOrders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!OrderStatuses.Contains(status)) return BadRequest(new { error = "Status must be open, confirmed, converted or cancelled." });
            if (o.Status == "converted" && status != "converted")
                return BadRequest(new { error = "Converted orders cannot change status." });
            if (status == "converted" && o.Status != "converted")
                return BadRequest(new { error = "Use the convert endpoint to mark an order converted." });
            o.Status = status;
        }
        if (req.Note is not null) o.Note = req.Note.Trim();
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(o));
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var o = await _db.SalesOrders.FindAsync(new object[] { id }, ct);
        if (o is null) return NotFound();
        _db.SalesOrders.Remove(o);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Convert an open/confirmed order to a tax invoice using the shared invoice engine.</summary>
    [HttpPost("{id:guid}/convert")]
    public async Task<IActionResult> Convert(Guid id, CancellationToken ct)
    {
        var o = await _db.SalesOrders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o is null) return NotFound();
        if (o.Status == "cancelled") return BadRequest(new { error = "Cancelled orders cannot be invoiced" });
        if (o.Status == "converted") return Conflict(new { error = "Order already converted" });

        var profile = await _db.BusinessProfiles.FirstOrDefaultAsync(ct);
        var client = o.ClientId.HasValue ? await _db.Clients.FirstOrDefaultAsync(c => c.Id == o.ClientId.Value, ct) : null;
        var clientState = client?.State ?? "";
        var req = new CreateInvoiceRequest(
            InvoiceType: "tax-invoice",
            ClientId: o.ClientId,
            ClientName: o.ClientNameSnapshot,
            InvoiceDate: DateTime.UtcNow.Date,
            ShowGST: true,
            ShowRoundOff: true,
            ProfileState: profile?.State,
            ProfileCountry: profile?.Country ?? "India",
            ProfileGstin: profile?.Gstin,
            ClientState: clientState,
            ClientGstin: client?.Gstin,
            ClientIsSEZ: client?.IsSEZ ?? false,
            PlaceOfSupply: clientState,
            Items: o.Items.Select(i => new InvoiceItemRequest(
                ProductId: i.ProductId,
                ProductName: i.ProductNameSnapshot,
                Quantity: i.Quantity,
                Rate: i.Rate,
                TaxPercent: i.TaxPercent)).ToList());

        var result = await _invoices.CreateGenerated(req, key: $"order-convert-{o.Id}", ct);
        // Only mark converted if invoice creation actually succeeded.
        if (result.Result is not CreatedAtActionResult)
            return result.Result ?? Ok(result.Value);

        o.Status = "converted";
        await _db.SaveChangesAsync(ct);
        return result.Result ?? Ok(result.Value);
    }

    private static SalesOrderDto ToDto(SalesOrder o) => new(o.Id, o.OrderNumber, o.ClientId, o.ClientNameSnapshot, o.OrderDate, o.Status, o.Total, o.Note,
        o.Items.Select(i => new SalesOrderItemDto(i.Id, i.ProductId, i.ProductNameSnapshot, i.Quantity, i.Rate, i.TaxPercent, i.LineTotal)).ToList());
}