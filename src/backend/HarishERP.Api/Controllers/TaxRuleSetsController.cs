using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

/// <summary>
/// Versioned GST rate masters. Invoices snapshot the version in Invoice.TaxSchemaVersion;
/// this endpoint resolves the rate that applies on a date so a new notification is a new row.
/// </summary>
[ApiController]
[Route("api/tax-rule-sets")]
[Authorize]
public sealed class TaxRuleSetsController : ControllerBase
{
    private readonly AppDbContext _db;
    public TaxRuleSetsController(AppDbContext db) => _db = db;

    [RequirePermission("gst.view")]
    [HttpGet]
    public async Task<ActionResult<List<TaxRuleSet>>> List(CancellationToken ct)
        => Ok(await _db.TaxRuleSets.OrderByDescending(x => x.EffectiveFrom).ThenBy(x => x.Code).ToListAsync(ct));

    [RequirePermission("gst.edit")]
    [HttpPost]
    public async Task<IActionResult> Upsert([FromBody] TaxRuleSet req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return BadRequest(new { error = "Code required" });
        req.Code = req.Code.Trim();
        if (!IsValidJson(req.RulesJson)) return BadRequest(new { error = "RulesJson must be a JSON array" });
        var row = await _db.TaxRuleSets.FirstOrDefaultAsync(x => x.Code == req.Code, ct);
        if (row is null)
        {
            row = new TaxRuleSet { Code = req.Code };
            _db.TaxRuleSets.Add(row);
        }
        row.Name = req.Name;
        row.EffectiveFrom = req.EffectiveFrom;
        row.Active = req.Active;
        row.RulesJson = req.RulesJson;
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [RequirePermission("gst.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var row = await _db.TaxRuleSets.FindAsync([id], ct);
        if (row is null) return NotFound();
        _db.TaxRuleSets.Remove(row);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [RequirePermission("gst.view")]
    [HttpGet("resolve")]
    public async Task<IActionResult> Resolve([FromQuery] string hsn, [FromQuery] DateTime? date, CancellationToken ct)
    {
        var on = (date ?? DateTime.UtcNow).Date;
        var sets = await _db.TaxRuleSets.Where(x => x.Active && x.EffectiveFrom <= on)
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
        foreach (var set in sets)
        {
            var match = FindRate(set.RulesJson, hsn);
            if (match is not null) return Ok(new { code = set.Code, name = set.Name, effectiveFrom = set.EffectiveFrom, hsn, rate = match.Value.Rate, cess = match.Value.Cess });
        }
        return NotFound(new { error = "No tax rule for HSN", hsn, date = on });
    }

    private static bool IsValidJson(string json)
    {
        try { using var doc = JsonDocument.Parse(json); return doc.RootElement.ValueKind == JsonValueKind.Array; }
        catch { return false; }
    }

    private static (decimal Rate, decimal Cess)? FindRate(string json, string hsn)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                var ruleHsn = row.TryGetProperty("hsn", out var h) ? h.GetString() ?? "" : "";
                if (!string.Equals(ruleHsn, hsn, StringComparison.OrdinalIgnoreCase) && ruleHsn != "*") continue;
                var rate = row.TryGetProperty("rate", out var r) && r.TryGetDecimal(out var rv) ? rv : 0;
                var cess = row.TryGetProperty("cess", out var c) && c.TryGetDecimal(out var cv) ? cv : 0;
                return (rate, cess);
            }
        }
        catch { /* invalid stored JSON behaves as no match */ }
        return null;
    }
}
