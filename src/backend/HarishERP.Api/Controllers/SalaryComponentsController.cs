using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/salary-components")]
[Authorize]
[RequireModule("payroll")]
public sealed class SalaryComponentsController : ControllerBase
{
    private static readonly string[] Types = ["earning", "deduction"];
    private readonly AppDbContext _db;
    public SalaryComponentsController(AppDbContext db) => _db = db;

    [RequirePermission("salary.view")]
    [HttpGet] public async Task<ActionResult<List<SalaryComponent>>> List(CancellationToken ct) => Ok(await _db.SalaryComponents.OrderBy(s => s.Name).ToListAsync(ct));

    [RequirePermission("salary.edit")]
    [HttpPost]
    public async Task<ActionResult<SalaryComponent>> Create([FromBody] SalaryComponent req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var type = string.IsNullOrWhiteSpace(req.Type) ? "earning" : req.Type.Trim().ToLowerInvariant();
        if (!Types.Contains(type)) return BadRequest(new { error = "Type must be earning or deduction." });
        if (req.DefaultAmount < 0) return BadRequest(new { error = "Default amount cannot be negative." });
        var row = new SalaryComponent { Name = req.Name.Trim(), Type = type, DefaultAmount = Math.Round(req.DefaultAmount, 2) };
        _db.SalaryComponents.Add(row);
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [RequirePermission("salary.edit")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SalaryComponent req, CancellationToken ct)
    {
        var s = await _db.SalaryComponents.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (req.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
            s.Name = req.Name.Trim();
        }
        if (req.Type is not null)
        {
            var type = req.Type.Trim().ToLowerInvariant();
            if (!Types.Contains(type)) return BadRequest(new { error = "Type must be earning or deduction." });
            s.Type = type;
        }
        if (req.DefaultAmount < 0) return BadRequest(new { error = "Default amount cannot be negative." });
        if (req.DefaultAmount != 0) s.DefaultAmount = Math.Round(req.DefaultAmount, 2);
        await _db.SaveChangesAsync(ct);
        return Ok(s);
    }

    [RequirePermission("salary.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.SalaryComponents.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        _db.SalaryComponents.Remove(s);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}