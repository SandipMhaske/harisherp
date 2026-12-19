using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.ReferenceData;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

// India reference-data package: geography, tax catalogs, payment terms, unit conversions
// and the two-step import/approval path. Reads are open to any signed-in user; writes and
// imports are Owner/Admin. Source-backed rows are global; tenant rows stay tenant-scoped.
[ApiController]
[Route("api/reference-package")]
[Authorize]
public sealed class ReferencePackageController(AppDbContext db, IReferenceImportService imports, ITenantContext tenants) : ControllerBase
{
    private const int SearchLimit = 25;

    [HttpGet("datasets")]
    public async Task<ActionResult<List<ReferenceDatasetDto>>> Datasets(CancellationToken ct) =>
        Ok(await db.ReferenceDatasets.OrderBy(d => d.Code)
            .Select(d => new ReferenceDatasetDto(d.Code, d.Name, d.OwnershipLevel, d.SourceName,
                d.SourceUrl, d.License, d.RefreshCadence, d.Status, d.RecordCount,
                d.LastImportedAtUtc, d.Notes))
            .ToListAsync(ct));

    [HttpGet("languages")]
    public async Task<ActionResult<List<LanguageDto>>> Languages(CancellationToken ct) =>
        Ok(await db.Languages.Where(l => l.IsActive).OrderBy(l => l.Name)
            .Select(l => new LanguageDto(l.Code, l.Name, l.NativeName, l.IsActive))
            .ToListAsync(ct));

    [HttpGet("timezones")]
    public async Task<ActionResult<List<TimeZoneDto>>> TimeZones(CancellationToken ct) =>
        Ok(await db.TimeZones.Where(z => z.IsActive).OrderBy(z => z.Code)
            .Select(z => new TimeZoneDto(z.Code, z.Name, z.IsActive))
            .ToListAsync(ct));

    [HttpGet("payment-terms")]
    public async Task<ActionResult<List<PaymentTermDto>>> PaymentTerms(CancellationToken ct)
    {
        var rows = await db.PaymentTerms.Where(t => t.IsActive).ToListAsync(ct);
        return Ok(rows
            .GroupBy(t => t.Code)
            .Select(g => g.OrderByDescending(t => t.TenantKey != null).First())
            .OrderBy(t => t.Days ?? int.MaxValue).ThenBy(t => t.Name)
            .Select(t => new PaymentTermDto(t.Id, t.Code, t.Name, t.Days, t.Kind, t.IsActive, t.TenantKey != null))
            .ToList());
    }

    [HttpPost("payment-terms")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<PaymentTermDto>> CreatePaymentTerm(
        [FromBody] SavePaymentTermRequest req, CancellationToken ct)
    {
        var code = (req.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(req.Name))
            return BadRequest("Code and name are required");
        if (req.Days is < 0) return BadRequest("Days must be zero or positive");
        if (await db.PaymentTerms.AnyAsync(t => t.Code == code && t.TenantKey != null, ct))
            return Conflict("This tenant already has a payment term with that code");

        var term = new PaymentTermDefinition
        {
            Code = code, Name = req.Name.Trim(), Days = req.Days,
            Kind = string.IsNullOrWhiteSpace(req.Kind) ? "net" : req.Kind.Trim().ToLowerInvariant(),
            IsActive = req.IsActive
        };
        db.PaymentTerms.Add(term);
        await db.SaveChangesAsync(ct);
        return Ok(new PaymentTermDto(term.Id, term.Code, term.Name, term.Days, term.Kind, term.IsActive, true));
    }

    [HttpDelete("payment-terms/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeactivatePaymentTerm(Guid id, CancellationToken ct)
    {
        var term = await db.PaymentTerms.FirstOrDefaultAsync(t => t.Id == id && t.TenantKey != null, ct);
        if (term is null) return NotFound();
        term.IsActive = false;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("states/{stateId:guid}/districts")]
    public async Task<ActionResult<List<DistrictDto>>> Districts(Guid stateId, CancellationToken ct) =>
        Ok(await db.Districts.Where(d => d.StateRegionId == stateId && d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new DistrictDto(d.Id, d.LgdCode, d.Name, d.NameLocal, d.IsActive))
            .ToListAsync(ct));

    [HttpGet("districts/{districtId:guid}/subdistricts")]
    public async Task<ActionResult<List<SubDistrictDto>>> SubDistricts(Guid districtId, CancellationToken ct) =>
        Ok(await db.SubDistricts.Where(s => s.DistrictId == districtId && s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new SubDistrictDto(s.Id, s.LgdCode, s.Name, s.NameLocal, s.IsActive))
            .ToListAsync(ct));

    [HttpGet("subdistricts/{subDistrictId:guid}/villages")]
    public async Task<ActionResult<List<VillageDto>>> Villages(Guid subDistrictId, CancellationToken ct) =>
        Ok(await db.Villages.Where(v => v.SubDistrictId == subDistrictId && v.IsActive)
            .OrderBy(v => v.Name)
            .Select(v => new VillageDto(v.Id, v.LgdCode, v.Name, v.NameLocal, v.PinCode, v.IsActive))
            .ToListAsync(ct));

    // A PIN maps to several offices; this returns every matching office, never one.
    [HttpGet("pincodes/{pinCode}")]
    public async Task<ActionResult<List<PostalOfficeDto>>> Pincode(string pinCode, CancellationToken ct)
    {
        if (pinCode.Length != 6 || !pinCode.All(char.IsAsciiDigit)) return BadRequest("PIN must be six digits");
        return Ok(await PostalOffices(o => o.PinCode == pinCode, ct));
    }

    [HttpGet("pincodes/search")]
    public async Task<ActionResult<List<PostalOfficeDto>>> PincodeSearch(
        [FromQuery] string q, CancellationToken ct) =>
        Ok(await PostalOffices(o => o.OfficeName.Contains(q) || o.CircleName.Contains(q), ct));

    [HttpGet("locations/search")]
    public async Task<ActionResult<List<LocationSearchResult>>> LocationSearch(
        [FromQuery] string q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q)) return Ok(new List<LocationSearchResult>());
        var term = q.Trim();
        var districts = await db.Districts.Where(d => d.Name.Contains(term))
            .OrderBy(d => d.Name).Take(SearchLimit)
            .Select(d => new LocationSearchResult("district", d.Name, d.LgdCode, string.Empty))
            .ToListAsync(ct);
        var subDistricts = await db.SubDistricts.Where(s => s.Name.Contains(term))
            .OrderBy(s => s.Name).Take(SearchLimit)
            .Select(s => new LocationSearchResult("subdistrict", s.Name, s.LgdCode, string.Empty))
            .ToListAsync(ct);
        var villages = await db.Villages.Where(v => v.Name.Contains(term))
            .OrderBy(v => v.Name).Take(SearchLimit)
            .Select(v => new LocationSearchResult("village", v.Name, v.LgdCode, v.PinCode))
            .ToListAsync(ct);
        return Ok(districts.Concat(subDistricts).Concat(villages).ToList());
    }

    [HttpGet("tax-types")]
    public async Task<ActionResult<List<TaxTypeDto>>> TaxTypes(CancellationToken ct) =>
        Ok(await db.TaxTypes.Where(t => t.IsActive).OrderBy(t => t.Code)
            .Select(t => new TaxTypeDto(t.Code, t.Name, t.Kind, t.CountryCode, t.IsActive))
            .ToListAsync(ct));

    [HttpGet("hsn-sac")]
    public async Task<ActionResult<List<HsnSacDto>>> HsnSac(
        [FromQuery] string? kind = null, [FromQuery] string? q = null, CancellationToken ct = default)
    {
        var query = db.HsnSacCodes.Where(h => h.IsActive);
        if (!string.IsNullOrWhiteSpace(kind)) query = query.Where(h => h.Kind == kind.ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(h => h.Code.StartsWith(term) || h.Description.Contains(term));
        }
        return Ok(await query.OrderBy(h => h.Code).Take(50)
            .Select(h => new HsnSacDto(h.Kind, h.Code, h.ParentCode, h.Description, h.Source, h.IsActive))
            .ToListAsync(ct));
    }

    [HttpGet("notifications")]
    public async Task<ActionResult<List<GstNotificationDto>>> Notifications(CancellationToken ct) =>
        Ok(await db.GstNotifications.OrderByDescending(n => n.NotificationDate)
            .Select(n => new GstNotificationDto(n.Id, n.NotificationNumber, n.NotificationDate,
                n.EffectiveFrom, n.SourceUrl, n.VerificationStatus, n.VerifiedAtUtc, n.Notes))
            .ToListAsync(ct));

    [HttpGet("unit-conversions")]
    public async Task<ActionResult<List<UnitConversionDto>>> UnitConversions(CancellationToken ct)
    {
        var rows = await db.UnitConversions.Where(c => c.IsActive).ToListAsync(ct);
        return Ok(rows
            .GroupBy(c => $"{c.TenantKey}|{c.ProductId}|{c.FromUnitCode}|{c.ToUnitCode}")
            .Select(g => g.OrderByDescending(c => c.TenantKey != null).First())
            .OrderBy(c => c.FromUnitCode).ThenBy(c => c.ToUnitCode)
            .Select(c => new UnitConversionDto(c.Id, c.ProductId, c.FromUnitCode, c.ToUnitCode,
                c.Factor, c.EffectiveFrom, c.EffectiveTo, c.IsActive))
            .ToList());
    }

    // A product-specific factor may override the generic packaging conversion; factor is a
    // plain ratio to the target unit (1 BOX = 24 PCS -> 24), stored as decimal.
    [HttpPost("unit-conversions")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<UnitConversionDto>> CreateUnitConversion(
        [FromBody] SaveUnitConversionRequest req, CancellationToken ct)
    {
        var from = (req.FromUnitCode ?? string.Empty).Trim().ToUpperInvariant();
        var to = (req.ToUnitCode ?? string.Empty).Trim().ToUpperInvariant();
        if (from.Length == 0 || to.Length == 0) return BadRequest("From and to units are required");
        if (from == to) return BadRequest("From and to units must differ");
        if (req.Factor <= 0) return BadRequest("Factor must be greater than zero");
        if (req.EffectiveTo is not null && req.EffectiveFrom is not null && req.EffectiveTo < req.EffectiveFrom)
            return BadRequest("Effective end must not precede the start");

        var fromExists = await db.UnitsOfMeasurement.AnyAsync(u => u.Code == from, ct);
        var toExists = await db.UnitsOfMeasurement.AnyAsync(u => u.Code == to, ct);
        if (!fromExists || !toExists) return BadRequest("Both units must exist");
        var duplicate = await db.UnitConversions.AnyAsync(c =>
            c.ProductId == req.ProductId && c.FromUnitCode == from && c.ToUnitCode == to, ct);
        if (duplicate) return Conflict("A conversion for these units already exists");
        var inverse = await db.UnitConversions.AnyAsync(c =>
            c.ProductId == req.ProductId && c.FromUnitCode == to && c.ToUnitCode == from, ct);
        if (inverse) return Conflict("The inverse conversion exists; remove it before adding the opposite direction");

        var conversion = new UnitConversion
        {
            ProductId = req.ProductId, FromUnitCode = from, ToUnitCode = to, Factor = req.Factor,
            EffectiveFrom = req.EffectiveFrom, EffectiveTo = req.EffectiveTo, IsActive = req.IsActive
        };
        db.UnitConversions.Add(conversion);
        await db.SaveChangesAsync(ct);
        return Ok(new UnitConversionDto(conversion.Id, conversion.ProductId, conversion.FromUnitCode,
            conversion.ToUnitCode, conversion.Factor, conversion.EffectiveFrom, conversion.EffectiveTo,
            conversion.IsActive));
    }

    [HttpDelete("unit-conversions/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeleteUnitConversion(Guid id, CancellationToken ct)
    {
        var conversion = await db.UnitConversions.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (conversion is null) return NotFound();
        if (conversion.TenantKey == null && tenants.TenantKey != null)
            return BadRequest("Platform conversions are read-only to a hosted tenant");
        conversion.IsActive = false;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ------------------------------------------------------------------ imports

    [HttpGet("imports")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<List<ImportBatchDto>>> ImportBatches(CancellationToken ct) =>
        Ok(await db.ImportBatches.OrderByDescending(b => b.CreatedAtUtc).Take(100)
            .Select(b => new ImportBatchDto(b.Id, b.DatasetCode, b.SourceName, b.SourceVersion,
                b.SourceUrl, b.License, b.FileName, b.FileHash, b.Status, b.TotalRecords,
                b.ValidRecords, b.ErrorRecords, b.CreatedAtUtc, b.AppliedAtUtc, b.Message))
            .ToListAsync(ct));

    [HttpGet("imports/{batchId:guid}/errors")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<List<ImportErrorDto>>> ImportErrors(Guid batchId, CancellationToken ct) =>
        Ok(await db.ImportStagedRows.Where(r => r.BatchId == batchId && !r.IsValid)
            .OrderBy(r => r.RowNumber).Take(500)
            .Select(r => new ImportErrorDto(r.RowNumber, r.Error, r.DataJson))
            .ToListAsync(ct));

    [HttpPost("imports/preview")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<ImportPreviewResult>> Preview(
        [FromBody] ImportPreviewRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.DatasetCode) || string.IsNullOrWhiteSpace(req.FileName))
            return BadRequest("datasetCode and fileName are required");
        try
        {
            var result = await imports.PreviewAsync(req.DatasetCode, new ImportMeta(
                req.SourceName, req.SourceVersion, req.SourceUrl, req.License),
                req.FileName, req.Content ?? string.Empty, User.Identity?.Name ?? "unknown", ct);
            return Ok(result);
        }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    [HttpPost("imports/{batchId:guid}/apply")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<ImportApplyResult>> Apply(Guid batchId, CancellationToken ct)
    {
        try
        {
            var result = await imports.ApplyAsync(batchId, User.Identity?.Name ?? "unknown", ct);
            return result.Status == "applied" ? Ok(result) : Conflict(result);
        }
        catch (ArgumentException ex) { return BadRequest(ex.Message); }
    }

    private async Task<List<PostalOfficeDto>> PostalOffices(
        System.Linq.Expressions.Expression<Func<PostalOffice, bool>> predicate, CancellationToken ct) =>
        await db.PostalOffices.Where(predicate).Where(o => o.IsActive)
            .OrderBy(o => o.OfficeName).Take(50)
            .Select(o => new PostalOfficeDto(o.PinCode, o.OfficeName, o.OfficeType, o.DeliveryStatus,
                o.CircleName, o.RegionName, o.DivisionName, o.DistrictName, o.StateName))
            .ToListAsync(ct);
}
