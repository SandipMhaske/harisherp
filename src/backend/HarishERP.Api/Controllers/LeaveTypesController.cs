using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/leave-types")]
[Authorize]
[RequireModule("hr")]
public sealed class LeaveTypesController : ControllerBase
{
    private readonly AppDbContext _db;
    public LeaveTypesController(AppDbContext db) => _db = db;
    [HttpGet] public async Task<ActionResult<List<LeaveType>>> List(CancellationToken ct) => Ok(await _db.LeaveTypes.OrderBy(l => l.Name).ToListAsync(ct));
    [Authorize(Roles = "Owner,Admin,HR")]
    [RequirePermission("leave.edit")]
    [HttpPost] public async Task<ActionResult<LeaveType>> Create([FromBody] LeaveType req, CancellationToken ct) { if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" }); if (req.DaysPerYear < 0) return BadRequest(new { error = "Days per year cannot be negative." }); var l = new LeaveType { Name = req.Name.Trim(), DaysPerYear = req.DaysPerYear }; _db.LeaveTypes.Add(l); await _db.SaveChangesAsync(ct); return Ok(l); }
    [Authorize(Roles = "Owner,Admin,HR")]
    [RequirePermission("leave.edit")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { var l = await _db.LeaveTypes.FindAsync(new object[] { id }, ct); if (l is null) return NotFound(); _db.LeaveTypes.Remove(l); await _db.SaveChangesAsync(ct); return NoContent(); }
}