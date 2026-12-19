using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/profiles")]
[Authorize]
public sealed class ProfilesController : ControllerBase
{
    private readonly AppDbContext _db;
    public ProfilesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<BusinessProfile>>> List(CancellationToken ct) =>
        Ok(await _db.BusinessProfiles.OrderBy(p => p.BusinessName).ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<BusinessProfile>> Create([FromBody] BusinessProfile req, CancellationToken ct)
    {
        _db.BusinessProfiles.Add(req);
        await _db.SaveChangesAsync(ct);
        return Ok(req);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await _db.BusinessProfiles.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        _db.BusinessProfiles.Remove(p);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}