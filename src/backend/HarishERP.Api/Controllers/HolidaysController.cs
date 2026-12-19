using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/holidays")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class HolidaysController : ControllerBase
{
    private readonly AppDbContext _db;
    public HolidaysController(AppDbContext db) => _db = db;
    [RequirePermission("holiday.view")]
    [HttpGet] public async Task<ActionResult<List<Holiday>>> List(CancellationToken ct) => Ok(await _db.Holidays.OrderBy(h => h.Date).ToListAsync(ct));
    [RequirePermission("holiday.edit")]
    [HttpPost] public async Task<ActionResult<Holiday>> Create([FromBody] Holiday req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Holiday name is required." });
        var h = new Holiday { Date = req.Date.Date, Name = req.Name.Trim() };
        _db.Holidays.Add(h);
        await _db.SaveChangesAsync(ct);
        return Ok(h);
    }
    [RequirePermission("holiday.edit")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { var h = await _db.Holidays.FindAsync(new object[] { id }, ct); if (h is null) return NotFound(); _db.Holidays.Remove(h); await _db.SaveChangesAsync(ct); return NoContent(); }
}