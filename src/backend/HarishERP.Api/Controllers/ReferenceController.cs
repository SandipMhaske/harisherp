using HarishERP.Application.DTOs;
using HarishERP.Domain.Common;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

// Reference data is three-layered: platform rows (TenantKey null) are shared and read-only
// to tenants, tenant rows may add or shadow a code, and the list endpoints resolve the
// tenant row first. Countries, states and currencies stay platform-owned (ISO/statutory).
[ApiController]
[Route("api/reference")]
[Authorize]
public sealed class ReferenceController(AppDbContext db, ITenantContext tenants) : ControllerBase
{
    [HttpGet("countries")]
    public async Task<ActionResult<List<CountryDto>>> Countries(CancellationToken ct) =>
        Ok(await db.Countries.OrderBy(c => c.Name)
            .Select(c => new CountryDto(c.Code, c.Iso3, c.Name, c.DialCode, c.CurrencyCode, c.IsActive))
            .ToListAsync(ct));

    [HttpGet("states")]
    public async Task<ActionResult<List<StateRegionDto>>> States(
        [FromQuery] string countryCode = "IN", CancellationToken ct = default) =>
        Ok(await db.StateRegions.Where(s => s.CountryCode == countryCode).OrderBy(s => s.Name)
            .Select(s => new StateRegionDto(s.CountryCode, s.Code, s.GstStateCode, s.Name, s.Kind, s.IsActive))
            .ToListAsync(ct));

    [HttpGet("currencies")]
    public async Task<ActionResult<List<CurrencyDto>>> Currencies(CancellationToken ct) =>
        Ok(await db.Currencies.OrderBy(c => c.Code)
            .Select(c => new CurrencyDto(c.Code, c.Name, c.Symbol, c.DecimalPrecision, c.IsActive))
            .ToListAsync(ct));

    [HttpGet("units")]
    public async Task<ActionResult<List<UnitDto>>> Units(CancellationToken ct)
    {
        var rows = await db.UnitsOfMeasurement.Where(u => u.IsActive).ToListAsync(ct);
        return Ok(PreferTenant(rows, u => u.Code).OrderBy(u => u.Code)
            .Select(u => new UnitDto(u.Id, u.Code, u.Name, u.Kind, u.IsActive, IsTenantRow(u))).ToList());
    }

    [HttpGet("payment-methods")]
    public async Task<ActionResult<List<PaymentMethodDto>>> PaymentMethods(CancellationToken ct)
    {
        var rows = await db.PaymentMethods.Where(m => m.IsActive).ToListAsync(ct);
        return Ok(PreferTenant(rows, m => m.Code).OrderBy(m => m.Name)
            .Select(m => new PaymentMethodDto(m.Id, m.Code, m.Name, m.IsActive, IsTenantRow(m))).ToList());
    }

    [HttpGet("lookups")]
    public async Task<ActionResult<List<LookupDto>>> Lookups(
        [FromQuery] string? domain = null, CancellationToken ct = default)
    {
        var query = db.ReferenceLookups.Where(l => l.IsActive);
        if (!string.IsNullOrWhiteSpace(domain)) query = query.Where(l => l.Domain == domain);
        var rows = await query.ToListAsync(ct);
        return Ok(PreferTenant(rows, l => l.Domain + "|" + l.Code)
            .OrderBy(l => l.Domain).ThenBy(l => l.SortOrder).ThenBy(l => l.Name)
            .Select(l => new LookupDto(l.Id, l.Domain, l.Code, l.Name, l.SortOrder, IsTenantRow(l))).ToList());
    }

    [HttpPost("units")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<UnitDto>> CreateUnit([FromBody] SaveUnitRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code required" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.UnitsOfMeasurement.AnyAsync(u => u.Code == code && u.TenantKey == tenants.TenantKey, ct))
            return Conflict(new { error = "A unit with this code already exists" });

        var unit = new UnitOfMeasurement
        {
            Code = code, Name = req.Name.Trim(), Kind = string.IsNullOrWhiteSpace(req.Kind) ? "count" : req.Kind.Trim(),
            IsActive = req.IsActive
        };
        db.UnitsOfMeasurement.Add(unit);
        await db.SaveChangesAsync(ct);
        return Ok(new UnitDto(unit.Id, unit.Code, unit.Name, unit.Kind, unit.IsActive, IsTenantRow(unit)));
    }

    [HttpPut("units/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<UnitDto>> UpdateUnit(Guid id, [FromBody] SaveUnitRequest req, CancellationToken ct)
    {
        var unit = await db.UnitsOfMeasurement.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null) return NotFound();
        if (!IsTenantRow(unit)) return BadRequest(new { error = "Platform reference rows are read-only" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });

        unit.Name = req.Name.Trim();
        unit.Kind = string.IsNullOrWhiteSpace(req.Kind) ? unit.Kind : req.Kind.Trim();
        unit.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return Ok(new UnitDto(unit.Id, unit.Code, unit.Name, unit.Kind, unit.IsActive, IsTenantRow(unit)));
    }

    [HttpDelete("units/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeactivateUnit(Guid id, CancellationToken ct) =>
        await DeactivateAsync(await db.UnitsOfMeasurement.FirstOrDefaultAsync(u => u.Id == id, ct), u => u.IsActive = false, ct);

    [HttpPost("payment-methods")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<PaymentMethodDto>> CreatePaymentMethod(
        [FromBody] SavePaymentMethodRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code required" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.PaymentMethods.AnyAsync(m => m.Code == code && m.TenantKey == tenants.TenantKey, ct))
            return Conflict(new { error = "A payment method with this code already exists" });

        var method = new PaymentMethodDefinition { Code = code, Name = req.Name.Trim(), IsActive = req.IsActive };
        db.PaymentMethods.Add(method);
        await db.SaveChangesAsync(ct);
        return Ok(new PaymentMethodDto(method.Id, method.Code, method.Name, method.IsActive, IsTenantRow(method)));
    }

    [HttpPut("payment-methods/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<PaymentMethodDto>> UpdatePaymentMethod(
        Guid id, [FromBody] SavePaymentMethodRequest req, CancellationToken ct)
    {
        var method = await db.PaymentMethods.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (method is null) return NotFound();
        if (!IsTenantRow(method)) return BadRequest(new { error = "Platform reference rows are read-only" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });

        method.Name = req.Name.Trim();
        method.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return Ok(new PaymentMethodDto(method.Id, method.Code, method.Name, method.IsActive, IsTenantRow(method)));
    }

    [HttpDelete("payment-methods/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeactivatePaymentMethod(Guid id, CancellationToken ct) =>
        await DeactivateAsync(await db.PaymentMethods.FirstOrDefaultAsync(m => m.Id == id, ct),
            m => m.IsActive = false, ct);

    [HttpPost("lookups")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<LookupDto>> CreateLookup([FromBody] SaveLookupRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Domain)) return BadRequest(new { error = "Domain required" });
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code required" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var domain = req.Domain.Trim().ToLowerInvariant();
        var code = req.Code.Trim().ToLowerInvariant();
        if (await db.ReferenceLookups.AnyAsync(
                l => l.Domain == domain && l.Code == code && l.TenantKey == tenants.TenantKey, ct))
            return Conflict(new { error = "A lookup with this domain and code already exists" });

        var lookup = new ReferenceLookup
        {
            Domain = domain, Code = code, Name = req.Name.Trim(), SortOrder = req.SortOrder, IsActive = req.IsActive
        };
        db.ReferenceLookups.Add(lookup);
        await db.SaveChangesAsync(ct);
        return Ok(new LookupDto(lookup.Id, lookup.Domain, lookup.Code, lookup.Name, lookup.SortOrder, IsTenantRow(lookup)));
    }

    [HttpPut("lookups/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<LookupDto>> UpdateLookup(
        Guid id, [FromBody] SaveLookupRequest req, CancellationToken ct)
    {
        var lookup = await db.ReferenceLookups.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lookup is null) return NotFound();
        if (!IsTenantRow(lookup)) return BadRequest(new { error = "Platform reference rows are read-only" });
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });

        lookup.Name = req.Name.Trim();
        lookup.SortOrder = req.SortOrder;
        lookup.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return Ok(new LookupDto(lookup.Id, lookup.Domain, lookup.Code, lookup.Name, lookup.SortOrder, IsTenantRow(lookup)));
    }

    [HttpDelete("lookups/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeactivateLookup(Guid id, CancellationToken ct) =>
        await DeactivateAsync(await db.ReferenceLookups.FirstOrDefaultAsync(l => l.Id == id, ct),
            l => l.IsActive = false, ct);

    // Effective-dated lookup: the caller asks for a date and gets only rates in force that day.
    [HttpGet("gst-rates")]
    public async Task<ActionResult<List<GstRateDto>>> GstRates(
        [FromQuery] DateTime? on = null, CancellationToken ct = default)
    {
        var date = (on ?? DateTime.UtcNow).Date;
        return Ok(await db.GstTaxRates
            .Where(r => r.IsActive && r.EffectiveFrom <= date && (r.EffectiveTo == null || r.EffectiveTo >= date))
            .OrderBy(r => r.Rate).ThenBy(r => r.Code)
            .Select(r => new GstRateDto(r.Id, r.Code, r.Description, r.Rate,
                r.EffectiveFrom, r.EffectiveTo, r.Source, r.SourceReference,
                r.PublishedAt, r.LastVerifiedAt, r.Version, r.Status))
            .ToListAsync(ct));
    }

    // Full version chain for one code, newest first. Nothing is deleted, so an auditor can
    // see every rate that was ever in force and which notification introduced it.
    [HttpGet("gst-rates/history")]
    public async Task<ActionResult<List<GstRateDto>>> GstRateHistory(
        [FromQuery] string code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return BadRequest(new { error = "Code required" });
        return Ok(await db.GstTaxRates.Where(r => r.Code == code)
            .OrderByDescending(r => r.EffectiveFrom)
            .Select(r => new GstRateDto(r.Id, r.Code, r.Description, r.Rate,
                r.EffectiveFrom, r.EffectiveTo, r.Source, r.SourceReference,
                r.PublishedAt, r.LastVerifiedAt, r.Version, r.Status))
            .ToListAsync(ct));
    }

    // Statutory rates are append-only: a change inserts a new effective-dated row so historical
    // invoices keep the rate they were filed with. A later start date closes the previous
    // open-ended row (metadata only) and increments the version. No rate is seeded; an
    // administrator records it with its official source and verification date.
    [HttpPost("gst-rates")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<GstRateDto>> CreateGstRate(
        [FromBody] CreateGstRateRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code required" });
        if (string.IsNullOrWhiteSpace(req.Source))
            return BadRequest(new { error = "Source is required for statutory rates" });
        if (req.Rate is < 0 or > 100) return BadRequest(new { error = "Rate must be between 0 and 100" });
        if (req.EffectiveTo is not null && req.EffectiveTo < req.EffectiveFrom)
            return BadRequest(new { error = "EffectiveTo must not precede EffectiveFrom" });

        var code = req.Code.Trim();
        var from = req.EffectiveFrom.Date;
        var to = req.EffectiveTo?.Date;
        var existing = await db.GstTaxRates.Where(r => r.Code == code && r.IsActive).ToListAsync(ct);

        foreach (var row in existing)
        {
            var overlaps = row.EffectiveFrom <= (to ?? DateTime.MaxValue) &&
                           (row.EffectiveTo is null || row.EffectiveTo >= from);
            if (!overlaps) continue;

            var closesAtNewStart = row.TenantKey == tenants.TenantKey && row.EffectiveFrom < from && row.EffectiveTo is null;
            if (!closesAtNewStart)
                return Conflict(new { error = "The new effective period overlaps an existing rate version" });

            row.EffectiveTo = from.AddDays(-1); // close the previous open-ended version, never its rate
        }

        var version = existing.Count == 0 ? 1 : existing.Max(r => r.Version) + 1;
        var rate = new GstTaxRate
        {
            Code = code,
            Description = req.Description ?? string.Empty,
            Rate = req.Rate,
            EffectiveFrom = from,
            EffectiveTo = to,
            Source = req.Source.Trim(),
            SourceReference = req.SourceReference ?? string.Empty,
            PublishedAt = req.PublishedAt,
            LastVerifiedAt = req.Verified ? (req.LastVerifiedAt ?? DateTime.UtcNow) : req.LastVerifiedAt,
            Status = req.Verified ? "verified" : "unverified",
            Version = version,
            IsActive = true
        };
        db.GstTaxRates.Add(rate);
        await db.SaveChangesAsync(ct);

        return Ok(new GstRateDto(rate.Id, rate.Code, rate.Description, rate.Rate,
            rate.EffectiveFrom, rate.EffectiveTo, rate.Source, rate.SourceReference,
            rate.PublishedAt, rate.LastVerifiedAt, rate.Version, rate.Status));
    }

    // A tenant owns only rows stamped with its own key; platform rows are shared and immutable.
    // In a single-tenant install (no key) the local admin owns null-key rows.
    private bool IsTenantRow(BaseEntity row) => row.TenantKey == tenants.TenantKey;

    private async Task<IActionResult> DeactivateAsync<T>(T? row, Action<T> deactivate, CancellationToken ct)
        where T : BaseEntity
    {
        if (row is null) return NotFound();
        if (!IsTenantRow(row)) return BadRequest(new { error = "Platform reference rows are read-only" });
        deactivate(row);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // Tenant rows win over a platform row with the same code. In single-tenant installs the
    // uniqueness checks prevent duplicates, so the ordering is only relevant when hosted.
    private static IEnumerable<T> PreferTenant<T>(IEnumerable<T> rows, Func<T, string> key)
        where T : BaseEntity =>
        rows.GroupBy(key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(r => r.TenantKey is not null).First());
}
