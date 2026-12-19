using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/suppliers")]
[Authorize]
[RequireModule("purchases")]
public sealed class SuppliersController : ControllerBase
{
    private readonly AppDbContext _db;
    public SuppliersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierDto>>> List(
        [FromQuery] string? search = null,
        [FromQuery] bool? active = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _db.Suppliers.AsQueryable();
        if (active is not null) query = query.Where(s => s.IsActive == active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(s)
                || x.Gstin.Contains(s) || x.Phone.Contains(s) || x.City.ToLower().Contains(s));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new SupplierDto(x.Id, x.Name, x.Gstin, x.Pan, x.Address, x.City, x.State,
                x.Country, x.Email, x.Phone, x.PaymentTerms, x.IsActive))
            .ToListAsync(ct);

        return Ok(new PagedResult<SupplierDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SupplierDto>> Get(Guid id, CancellationToken ct)
    {
        var s = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        return s is null ? NotFound() : Ok(ToDto(s));
    }

    [HttpPost]
    [Authorize(Roles = "Owner,Admin,Accountant")]
    public async Task<ActionResult<SupplierDto>> Create([FromBody] SaveSupplierRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });

        var gstin = GstinValidator.Normalize(req.Gstin);
        if (gstin.Length > 0 && !GstinValidator.IsValid(gstin))
            return BadRequest(new { error = "GSTIN is not valid (15 characters, checksum failed)" });
        if (gstin.Length > 0 && await _db.Suppliers.AnyAsync(s => s.Gstin == gstin, ct))
            return Conflict(new { error = "A supplier with this GSTIN already exists" });

        var supplier = new Supplier();
        Apply(supplier, req, gstin);
        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(supplier));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Owner,Admin,Accountant")]
    public async Task<ActionResult<SupplierDto>> Update(Guid id, [FromBody] SaveSupplierRequest req, CancellationToken ct)
    {
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (supplier is null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });

        var gstin = GstinValidator.Normalize(req.Gstin);
        if (gstin.Length > 0 && !GstinValidator.IsValid(gstin))
            return BadRequest(new { error = "GSTIN is not valid (15 characters, checksum failed)" });
        if (gstin.Length > 0 && await _db.Suppliers.AnyAsync(s => s.Gstin == gstin && s.Id != id, ct))
            return Conflict(new { error = "A supplier with this GSTIN already exists" });

        Apply(supplier, req, gstin);
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(supplier));
    }

    // Deactivate instead of delete: historical purchases keep their link.
    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (supplier is null) return NotFound();
        supplier.IsActive = false;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // Explicit, non-destructive migration of the legacy free-text supplier names.
    // Only exact GSTIN or exact (trimmed, case-insensitive) name matches are linked; anything
    // ambiguous is left untouched rather than guessed.
    [HttpPost("backfill")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Backfill(CancellationToken ct)
    {
        var purchases = await _db.Purchases.Where(p => p.SupplierId == null).ToListAsync(ct);
        var suppliers = await _db.Suppliers.ToListAsync(ct);
        var created = 0;
        var linked = 0;
        var skipped = 0;

        foreach (var purchase in purchases)
        {
            var gstin = GstinValidator.Normalize(purchase.SupplierGstin);
            var name = (purchase.SupplierName ?? string.Empty).Trim();
            if (name.Length == 0 && gstin.Length == 0) { skipped++; continue; }

            var match = gstin.Length > 0
                ? suppliers.FirstOrDefault(s => s.Gstin == gstin)
                : suppliers.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase) && s.Gstin.Length == 0);

            if (match is null)
            {
                match = new Supplier
                {
                    Name = name.Length > 0 ? name : gstin,
                    Gstin = gstin,
                    Address = purchase.SupplierAddress ?? string.Empty,
                    Country = "India",
                    IsActive = true
                };
                _db.Suppliers.Add(match);
                suppliers.Add(match);
                created++;
            }

            purchase.SupplierId = match.Id;
            linked++;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { suppliersCreated = created, purchasesLinked = linked, skipped });
    }

    private static void Apply(Supplier supplier, SaveSupplierRequest req, string gstin)
    {
        supplier.Name = req.Name.Trim();
        supplier.Gstin = gstin;
        supplier.Pan = (req.Pan ?? string.Empty).Trim().ToUpperInvariant();
        supplier.Address = req.Address ?? string.Empty;
        supplier.City = req.City ?? string.Empty;
        supplier.State = req.State ?? string.Empty;
        supplier.Country = string.IsNullOrWhiteSpace(req.Country) ? "India" : req.Country;
        supplier.Email = req.Email ?? string.Empty;
        supplier.Phone = req.Phone ?? string.Empty;
        supplier.PaymentTerms = req.PaymentTerms ?? string.Empty;
        supplier.IsActive = req.IsActive;
    }

    private static SupplierDto ToDto(Supplier s) =>
        new(s.Id, s.Name, s.Gstin, s.Pan, s.Address, s.City, s.State, s.Country,
            s.Email, s.Phone, s.PaymentTerms, s.IsActive);
}
