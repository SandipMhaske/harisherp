using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/designations")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class DesignationsController : ControllerBase
{
    private readonly AppDbContext _db;
    public DesignationsController(AppDbContext db) => _db = db;
    [RequirePermission("designation.view")]
    [HttpGet] public async Task<ActionResult<List<Designation>>> List(CancellationToken ct) => Ok(await _db.Designations.OrderBy(d => d.Name).ToListAsync(ct));
    [RequirePermission("designation.edit")]
    [HttpPost] public async Task<ActionResult<Designation>> Create([FromBody] Designation req, CancellationToken ct) { if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(); var d = new Designation { Name = req.Name.Trim() }; _db.Designations.Add(d); await _db.SaveChangesAsync(ct); return Ok(d); }
    [RequirePermission("designation.edit")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { var d = await _db.Designations.FindAsync(new object[] { id }, ct); if (d is null) return NotFound(); _db.Designations.Remove(d); await _db.SaveChangesAsync(ct); return NoContent(); }
}