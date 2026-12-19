using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/salary-structures")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("payroll")]
public sealed class SalaryStructuresController : ControllerBase
{
    private readonly AppDbContext _db;
    public SalaryStructuresController(AppDbContext db) => _db = db;

    [RequirePermission("salary.view")]
    [HttpGet] public async Task<ActionResult<List<SalaryStructure>>> List(CancellationToken ct) => Ok(await _db.SalaryStructures.OrderBy(s => s.Name).ToListAsync(ct));

    [RequirePermission("salary.edit")]
    [HttpPost]
    public async Task<ActionResult<SalaryStructure>> Create([FromBody] SalaryStructure req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var row = new SalaryStructure { Name = req.Name.Trim(), ComponentsJson = string.IsNullOrWhiteSpace(req.ComponentsJson) ? "[]" : req.ComponentsJson };
        _db.SalaryStructures.Add(row);
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [RequirePermission("salary.edit")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SalaryStructure req, CancellationToken ct)
    {
        var s = await _db.SalaryStructures.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (req.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
            s.Name = req.Name.Trim();
        }
        s.ComponentsJson = req.ComponentsJson ?? s.ComponentsJson;
        await _db.SaveChangesAsync(ct);
        return Ok(s);
    }

    [RequirePermission("salary.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.SalaryStructures.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        _db.SalaryStructures.Remove(s);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}