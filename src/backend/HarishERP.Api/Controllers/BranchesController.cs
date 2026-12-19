using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/branches")]
[Authorize]
public sealed class BranchesController : ControllerBase
{
    private readonly AppDbContext _db;
    public BranchesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Branch>>> List([FromQuery] bool activeOnly = false, CancellationToken ct = default)
    {
        var q = _db.Branches.AsQueryable();
        if (activeOnly) q = q.Where(b => b.Active);
        return Ok(await q.OrderBy(b => b.Name).ToListAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => await _db.Branches.FindAsync(new object[] { id }, ct) is { } b ? Ok(b) : NotFound();

    [HttpPost]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<Branch>> Create([FromBody] Branch req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        req.Name = req.Name.Trim();
        _db.Branches.Add(req);
        await _db.SaveChangesAsync(ct);
        return Ok(req);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBranchRequest req, CancellationToken ct)
    {
        var b = await _db.Branches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound();
        if (req.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
            b.Name = req.Name.Trim();
        }
        if (req.Code is not null) b.Code = req.Code.Trim();
        if (req.Active is { } active) b.Active = active;
        await _db.SaveChangesAsync(ct);
        return Ok(b);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var b = await _db.Branches.FindAsync(new object[] { id }, ct);
        if (b is null) return NotFound();
        _db.Branches.Remove(b);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}

public record UpdateBranchRequest(string? Name = null, string? Code = null, bool? Active = null);
