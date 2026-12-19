using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/statutory-rules")]
[Authorize]
[RequireModule("payroll")]
public sealed class StatutoryRulesController : ControllerBase
{
    private readonly AppDbContext _db;
    public StatutoryRulesController(AppDbContext db) => _db = db;

    private static string? Validate(StatutoryRule r)
    {
        if (string.IsNullOrWhiteSpace(r.Code)) return "Code is required.";
        if (string.IsNullOrWhiteSpace(r.Name)) return "Name is required.";
        if (r.Rate < 0 || r.Ceiling < 0 || r.Threshold < 0 || r.FlatAmount < 0) return "Statutory amounts cannot be negative.";
        if (r.Rate > 100) return "Rate percent cannot exceed 100.";
        return null;
    }

    [RequirePermission("salary.view")]
    [HttpGet] public async Task<ActionResult<List<StatutoryRule>>> List(CancellationToken ct) => Ok(await _db.StatutoryRules.OrderBy(s => s.Code).ThenBy(s => s.Name).ToListAsync(ct));

    [RequirePermission("salary.edit")]
    [HttpPost]
    public async Task<ActionResult<StatutoryRule>> Create([FromBody] StatutoryRule req, CancellationToken ct)
    {
        var error = Validate(req);
        if (error is not null) return BadRequest(new { error });
        var row = new StatutoryRule
        {
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Value = (req.Value ?? "").Trim(),
            Rate = Math.Round(req.Rate, 4),
            Ceiling = Math.Round(req.Ceiling, 2),
            Threshold = Math.Round(req.Threshold, 2),
            FlatAmount = Math.Round(req.FlatAmount, 2),
            EffectiveFrom = req.EffectiveFrom?.Date,
            Active = req.Active
        };
        _db.StatutoryRules.Add(row);
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [RequirePermission("salary.edit")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] StatutoryRule req, CancellationToken ct)
    {
        var s = await _db.StatutoryRules.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (req.Rate < 0 || req.Ceiling < 0 || req.Threshold < 0 || req.FlatAmount < 0) return BadRequest(new { error = "Statutory amounts cannot be negative." });
        if (req.Rate > 100) return BadRequest(new { error = "Rate percent cannot exceed 100." });
        if (!string.IsNullOrWhiteSpace(req.Name)) s.Name = req.Name.Trim();
        if (req.Value is not null) s.Value = req.Value.Trim();
        if (!string.IsNullOrWhiteSpace(req.Code)) s.Code = req.Code.Trim().ToUpperInvariant();
        s.Rate = Math.Round(req.Rate, 4);
        s.Ceiling = Math.Round(req.Ceiling, 2);
        s.Threshold = Math.Round(req.Threshold, 2);
        s.FlatAmount = Math.Round(req.FlatAmount, 2);
        s.EffectiveFrom = req.EffectiveFrom?.Date;
        s.Active = req.Active;
        await _db.SaveChangesAsync(ct);
        return Ok(s);
    }

    [RequirePermission("salary.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.StatutoryRules.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        _db.StatutoryRules.Remove(s);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}