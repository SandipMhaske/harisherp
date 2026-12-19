using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/products")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("products")]
public sealed class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ProductsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> List(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var q = _db.Products.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(p => p.Name.ToLower().Contains(s) || p.Hsn.Contains(s));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(p => p.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new ProductDto(p.Id, p.Name, p.Hsn, p.PurchasePrice, p.SellingPrice, p.Rate, p.TaxPercent, p.Unit, p.Stock, p.MinStock, p.Description, p.ExpiryTracking, p.ShelfLifeDays, p.WarningDays, p.MinSaleableDays, p.ReorderQty, p.ValuationMethod, p.AverageCost, p.TrackSerial))
            .ToListAsync(ct);
        return Ok(new PagedResult<ProductDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize });
    }

    /// <summary>Legacy `suggestGstRate`: HSN/SAC to GST rate hint. Unknown codes return 200 with nulls.</summary>
    [HttpGet("hsn-rate")]
    public ActionResult<object> HsnRate([FromQuery] string? code)
    {
        var suggestion = HsnRates.Suggest(code);
        return Ok(suggestion is null
            ? new { code, rate = (int?)null, label = (string?)null, matchedCode = (string?)null }
            : new { code, rate = (int?)suggestion.Rate, label = (string?)suggestion.Label, matchedCode = (string?)suggestion.MatchedCode });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> Get(Guid id, CancellationToken ct)
    {
        var p = await _db.Products.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        return Ok(new ProductDto(p.Id, p.Name, p.Hsn, p.PurchasePrice, p.SellingPrice, p.Rate, p.TaxPercent, p.Unit, p.Stock, p.MinStock, p.Description, p.ExpiryTracking, p.ShelfLifeDays, p.WarningDays, p.MinSaleableDays, p.ReorderQty, p.ValuationMethod, p.AverageCost, p.TrackSerial));
    }

    private static string? Validate(decimal purchasePrice, decimal sellingPrice, decimal rate, decimal taxPercent,
        decimal averageCost, int shelfLifeDays, int warningDays, int minSaleableDays, decimal reorderQty)
    {
        if (purchasePrice < 0 || sellingPrice < 0 || rate < 0 || averageCost < 0) return "Prices and costs cannot be negative.";
        if (taxPercent is < 0 or > 100) return "Tax percent must be between 0 and 100.";
        if (shelfLifeDays < 0 || warningDays < 0 || minSaleableDays < 0) return "Shelf-life days cannot be negative.";
        if (reorderQty < 0) return "Reorder quantity cannot be negative.";
        return null;
    }

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create([FromBody] CreateProductRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var error = Validate(req.PurchasePrice, req.SellingPrice, req.Rate, req.TaxPercent, req.AverageCost,
            req.ShelfLifeDays, req.WarningDays, req.MinSaleableDays, req.ReorderQty);
        if (error is not null) return BadRequest(new { error });
        var p = new Product
        {
            Name = req.Name.Trim(),
            Hsn = req.Hsn ?? "",
            PurchasePrice = req.PurchasePrice,
            SellingPrice = req.SellingPrice,
            Rate = req.Rate == 0 ? req.SellingPrice : req.Rate,
            TaxPercent = req.TaxPercent,
            Unit = req.Unit ?? "Nos",
            Stock = req.Stock,
            MinStock = req.MinStock,
            Description = req.Description ?? "",
            ExpiryTracking = req.ExpiryTracking ?? "none",
            ShelfLifeDays = req.ShelfLifeDays,
            WarningDays = req.WarningDays,
            MinSaleableDays = req.MinSaleableDays,
            ReorderQty = req.ReorderQty,
            ValuationMethod = req.ValuationMethod ?? "weighted-avg",
            AverageCost = req.AverageCost,
            TrackSerial = req.TrackSerial
        };
        _db.Products.Add(p);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = p.Id }, new ProductDto(p.Id, p.Name, p.Hsn, p.PurchasePrice, p.SellingPrice, p.Rate, p.TaxPercent, p.Unit, p.Stock, p.MinStock, p.Description, p.ExpiryTracking, p.ShelfLifeDays, p.WarningDays, p.MinSaleableDays, p.ReorderQty, p.ValuationMethod, p.AverageCost, p.TrackSerial));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProductDto>> Update(Guid id, [FromBody] UpdateProductRequest req, CancellationToken ct)
    {
        var p = await _db.Products.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        if (req.Name is not null && string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name cannot be empty" });
        var error = Validate(
            req.PurchasePrice ?? p.PurchasePrice, req.SellingPrice ?? p.SellingPrice, req.Rate ?? p.Rate,
            req.TaxPercent ?? p.TaxPercent, req.AverageCost ?? p.AverageCost,
            req.ShelfLifeDays ?? p.ShelfLifeDays, req.WarningDays ?? p.WarningDays,
            req.MinSaleableDays ?? p.MinSaleableDays, req.ReorderQty ?? p.ReorderQty);
        if (error is not null) return BadRequest(new { error });
        if (req.Name is not null) p.Name = req.Name.Trim();
        if (req.Hsn is not null) p.Hsn = req.Hsn;
        if (req.PurchasePrice is not null) p.PurchasePrice = req.PurchasePrice.Value;
        if (req.SellingPrice is not null) p.SellingPrice = req.SellingPrice.Value;
        if (req.Rate is not null) p.Rate = req.Rate.Value;
        if (req.TaxPercent is not null) p.TaxPercent = req.TaxPercent.Value;
        if (req.Unit is not null) p.Unit = req.Unit;
        if (req.Stock is not null) p.Stock = req.Stock.Value;
        if (req.MinStock is not null) p.MinStock = req.MinStock.Value;
        if (req.Description is not null) p.Description = req.Description;
        if (req.ExpiryTracking is not null) p.ExpiryTracking = req.ExpiryTracking;
        if (req.ShelfLifeDays is not null) p.ShelfLifeDays = req.ShelfLifeDays.Value;
        if (req.WarningDays is not null) p.WarningDays = req.WarningDays.Value;
        if (req.MinSaleableDays is not null) p.MinSaleableDays = req.MinSaleableDays.Value;
        if (req.ReorderQty is not null) p.ReorderQty = req.ReorderQty.Value;
        if (req.ValuationMethod is not null) p.ValuationMethod = req.ValuationMethod;
        if (req.AverageCost is not null) p.AverageCost = req.AverageCost.Value;
        if (req.TrackSerial is not null) p.TrackSerial = req.TrackSerial.Value;
        await _db.SaveChangesAsync(ct);
        return Ok(new ProductDto(p.Id, p.Name, p.Hsn, p.PurchasePrice, p.SellingPrice, p.Rate, p.TaxPercent, p.Unit, p.Stock, p.MinStock, p.Description, p.ExpiryTracking, p.ShelfLifeDays, p.WarningDays, p.MinSaleableDays, p.ReorderQty, p.ValuationMethod, p.AverageCost, p.TrackSerial));
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await _db.Products.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        _db.Products.Remove(p);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}