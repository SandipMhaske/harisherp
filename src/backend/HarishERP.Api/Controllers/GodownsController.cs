using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/godowns")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("godowns")]
public sealed class GodownsController : ControllerBase
{
    private readonly AppDbContext _db;
    public GodownsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Godown>>> List([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var q = _db.Godowns.AsQueryable();
        if (branchId.HasValue) q = q.Where(g => g.BranchId == branchId.Value);
        return Ok(await q.OrderBy(g => g.Name).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<ActionResult<Godown>> Create([FromBody] Godown req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest();
        var g = new Godown { Name = req.Name.Trim(), BranchId = req.BranchId };
        _db.Godowns.Add(g);
        await _db.SaveChangesAsync(ct);
        return Ok(g);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var g = await _db.Godowns.FindAsync(new object[] { id }, ct);
        if (g is null) return NotFound();
        _db.Godowns.Remove(g);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}