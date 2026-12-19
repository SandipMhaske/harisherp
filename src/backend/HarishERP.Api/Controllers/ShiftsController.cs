using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/shifts")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class ShiftsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ShiftsController(AppDbContext db) => _db = db;

    [RequirePermission("shift.view")]
    [HttpGet] public async Task<ActionResult<List<Shift>>> List(CancellationToken ct) => Ok(await _db.Shifts.OrderBy(s => s.Name).ToListAsync(ct));

    [RequirePermission("shift.edit")]
    [HttpPost]
    public async Task<ActionResult<Shift>> Create([FromBody] Shift req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Shift name is required." });
        if (req.Start.HasValue && req.End.HasValue && req.Start == req.End) return BadRequest(new { error = "Shift start and end cannot be the same." });
        var row = new Shift { Name = req.Name.Trim(), Start = req.Start, End = req.End };
        _db.Shifts.Add(row);
        await _db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [RequirePermission("shift.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.Shifts.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        _db.Shifts.Remove(s);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}