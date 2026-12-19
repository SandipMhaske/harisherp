using System.Globalization;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/attendance-locks")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class AttendanceLocksController : ControllerBase
{
    private readonly AppDbContext _db;
    public AttendanceLocksController(AppDbContext db) => _db = db;

    [RequirePermission("attendance.view")]
    [HttpGet]
    public async Task<ActionResult<List<AttendanceLock>>> List(CancellationToken ct) =>
        Ok(await _db.AttendanceLocks.OrderByDescending(l => l.FromDate).ToListAsync(ct));

    [RequirePermission("attendance.edit")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AttendanceLockRequest req, CancellationToken ct)
    {
        DateTime from;
        DateTime to;
        if (!string.IsNullOrWhiteSpace(req.Month))
        {
            if (!DateTime.TryParseExact(req.Month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out from))
                return BadRequest(new { error = "month (YYYY-MM) is required" });
            to = from.AddMonths(1).AddDays(-1);
        }
        else
        {
            from = (req.FromDate ?? DateTime.UtcNow.Date).Date;
            to = (req.ToDate ?? from).Date;
            if (to < from) return BadRequest(new { error = "toDate must be on or after fromDate" });
        }

        if (await _db.AttendanceLocks.AnyAsync(l => l.EmployeeId == req.EmployeeId && l.FromDate == from && l.ToDate == to, ct))
            return BadRequest(new { error = "Period already locked" });

        var lockRow = new AttendanceLock
        {
            EmployeeId = req.EmployeeId, FromDate = from, ToDate = to, Reason = req.Reason ?? "Payroll processing"
        };
        _db.AttendanceLocks.Add(lockRow);
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, @lock = lockRow });
    }

    [RequirePermission("attendance.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var l = await _db.AttendanceLocks.FindAsync(new object[] { id }, ct);
        if (l is null) return NotFound();
        _db.AttendanceLocks.Remove(l);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}

public record AttendanceLockRequest(string? Month = null, DateTime? FromDate = null, DateTime? ToDate = null, Guid? EmployeeId = null, string? Reason = null);
