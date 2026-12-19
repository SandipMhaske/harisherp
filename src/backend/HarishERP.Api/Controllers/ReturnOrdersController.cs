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
[Route("api/return-orders")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("billing")]
public sealed class ReturnOrdersController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReturnOrdersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ReturnOrderDto>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var total = await _db.ReturnOrders.CountAsync(ct);
        var items = await _db.ReturnOrders.Include(r => r.Items).OrderByDescending(r => r.ReturnDate).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<ReturnOrderDto> { Items = items.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpPost]
    public async Task<ActionResult<ReturnOrderDto>> Create([FromBody] CreateReturnOrderRequest req, CancellationToken ct)
    {
        if (req.Items is null || req.Items.Count == 0)
            return BadRequest(new { error = "At least one return item is required." });
        if (ValidateItems(req.Items) is { } error)
            return BadRequest(new { error });
        var r = new ReturnOrder
        {
            ReturnNumber = req.ReturnNumber ?? $"RET-{DateTime.UtcNow:yyyyMMddHHmmss}",
            InvoiceId = req.InvoiceId,
            InvoiceNumber = req.InvoiceNumber ?? "",
            ClientId = req.ClientId,
            ClientNameSnapshot = req.ClientName ?? "",
            ReturnDate = req.ReturnDate ?? DateTime.UtcNow.Date,
            Reason = req.Reason ?? ""
        };
        foreach (var it in req.Items ?? new())
        {
            var lineTotal = it.Quantity * it.Rate;
            r.Items.Add(new ReturnOrderItem { ProductId = it.ProductId, ProductNameSnapshot = it.ProductName ?? "", Quantity = it.Quantity, Rate = it.Rate, TaxPercent = it.TaxPercent, LineTotal = lineTotal });
            r.Total += lineTotal;
        }
        _db.ReturnOrders.Add(r);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), null, ToDto(r));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ReturnOrderDto>> Update(Guid id, [FromBody] CreateReturnOrderRequest req, CancellationToken ct)
    {
        if (req.Items is not null)
        {
            if (req.Items.Count == 0)
                return BadRequest(new { error = "At least one return item is required." });
            if (ValidateItems(req.Items) is { } error)
                return BadRequest(new { error });
        }
        var r = await _db.ReturnOrders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (r is null) return NotFound();

        if (req.ReturnNumber is not null) r.ReturnNumber = req.ReturnNumber;
        if (req.InvoiceId is { } invoiceId) r.InvoiceId = invoiceId;
        if (req.InvoiceNumber is not null) r.InvoiceNumber = req.InvoiceNumber;
        if (req.ClientId is { } clientId) r.ClientId = clientId;
        if (req.ClientName is not null) r.ClientNameSnapshot = req.ClientName;
        if (req.ReturnDate is { } returnDate) r.ReturnDate = returnDate.Date;
        if (req.Reason is not null) r.Reason = req.Reason;

        if (req.Items is not null)
        {
            r.Items.Clear();
            r.Total = 0;
            foreach (var it in req.Items)
            {
                var lineTotal = it.Quantity * it.Rate;
                var item = new ReturnOrderItem { ProductId = it.ProductId, ProductNameSnapshot = it.ProductName ?? "", Quantity = it.Quantity, Rate = it.Rate, TaxPercent = it.TaxPercent, LineTotal = lineTotal };
                _db.ReturnOrderItems.Add(item);
                r.Items.Add(item);
                r.Total += lineTotal;
            }
        }

        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(r));
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var r = await _db.ReturnOrders.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        _db.ReturnOrders.Remove(r);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string? ValidateItems(IEnumerable<CreateReturnOrderItemRequest> items)
    {
        foreach (var it in items)
        {
            if (it.Quantity <= 0) return "Item quantity must be greater than zero.";
            if (it.Rate < 0) return "Item rate cannot be negative.";
            if (it.TaxPercent is < 0 or > 100) return "Item tax percent must be between 0 and 100.";
        }
        return null;
    }

    private static ReturnOrderDto ToDto(ReturnOrder r) => new(r.Id, r.ReturnNumber, r.InvoiceId, r.InvoiceNumber, r.ClientId, r.ClientNameSnapshot, r.ReturnDate, r.Reason, r.Total,
        r.Items.Select(i => new ReturnOrderItemDto(i.Id, i.ProductId, i.ProductNameSnapshot, i.Quantity, i.Rate, i.TaxPercent, i.LineTotal)).ToList());
}