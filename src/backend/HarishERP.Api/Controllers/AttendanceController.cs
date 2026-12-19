using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class AttendanceController(AppDbContext db, IErpPolicyService? policies = null) : ControllerBase
{
    private readonly AppDbContext _db = db;
    private static readonly string[] DefaultStatuses = ["P", "A", "L", "HD"];

    private async Task<string?> ValidateAsync(AttendanceRecord req, HrPolicy policy, CancellationToken ct)
    {
        if (req.EmployeeId == Guid.Empty) return "Employee is required.";
        if (!await _db.Employees.AnyAsync(e => e.Id == req.EmployeeId, ct)) return "Employee not found.";
        var status = (req.Status ?? "").Trim().ToUpperInvariant();
        if (status.Length == 0 || !DefaultStatuses.Contains(status)) return "Status must be P, A, L or HD.";
        var date = (req.Date == default ? DateTime.UtcNow.Date : req.Date).Date;
        if (policy.MaxBackdateAttendanceDays > 0 && date < DateTime.UtcNow.Date.AddDays(-policy.MaxBackdateAttendanceDays))
            return $"Attendance can only be marked within {policy.MaxBackdateAttendanceDays} day(s) of the date.";
        if (policy.EnforceAttendanceLocks)
        {
            var locked = await _db.AttendanceLocks.AnyAsync(l =>
                (l.EmployeeId == null || l.EmployeeId == req.EmployeeId) &&
                l.FromDate <= date && l.ToDate >= date, ct);
            if (locked) return "Attendance period is locked.";
        }
        return null;
    }

    private static DateTime NormalizeDate(DateTime value) => (value == default ? DateTime.UtcNow.Date : value).Date;
    private static string NormalizeStatus(string? value) => (value ?? "").Trim().ToUpperInvariant();

    [RequirePermission("attendance.view")]
    [HttpGet]
    public async Task<ActionResult<List<AttendanceRecord>>> List([FromQuery] Guid? employeeId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.AttendanceRecords.AsQueryable();
        if (employeeId.HasValue) q = q.Where(a => a.EmployeeId == employeeId.Value);
        if (from.HasValue) q = q.Where(a => a.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(a => a.Date <= to.Value.Date);
        return Ok(await q.OrderBy(a => a.Date).ToListAsync(ct));
    }

    [RequirePermission("attendance.edit")]
    [HttpPost]
    public async Task<ActionResult<AttendanceRecord>> Upsert([FromBody] AttendanceRecord req, CancellationToken ct)
    {
        var policy = (policies is null ? ErpPolicies.Defaults : await policies.GetAsync(ct)).Hr;
        var error = await ValidateAsync(req, policy, ct);
        if (error is not null) return BadRequest(new { error });
        var date = NormalizeDate(req.Date);
        var status = NormalizeStatus(req.Status);
        var existing = await _db.AttendanceRecords.FirstOrDefaultAsync(a => a.EmployeeId == req.EmployeeId && a.Date == date, ct);
        if (existing is null)
        {
            var r = new AttendanceRecord { EmployeeId = req.EmployeeId, Date = date, Status = status };
            _db.AttendanceRecords.Add(r);
            await _db.SaveChangesAsync(ct);
            return Ok(r);
        }
        existing.Status = status;
        await _db.SaveChangesAsync(ct);
        return Ok(existing);
    }

    [RequirePermission("attendance.edit")]
    [HttpPost("bulk")]
    public async Task<IActionResult> Bulk([FromBody] List<AttendanceRecord> reqs, CancellationToken ct)
    {
        if (reqs is null || reqs.Count == 0) return BadRequest(new { error = "No attendance rows provided." });
        var policy = (policies is null ? ErpPolicies.Defaults : await policies.GetAsync(ct)).Hr;
        foreach (var req in reqs)
        {
            var error = await ValidateAsync(req, policy, ct);
            if (error is not null) return BadRequest(new { error });
        }
        foreach (var req in reqs)
        {
            var date = NormalizeDate(req.Date);
            var status = NormalizeStatus(req.Status);
            var existing = await _db.AttendanceRecords.FirstOrDefaultAsync(a => a.EmployeeId == req.EmployeeId && a.Date == date, ct);
            if (existing is null) _db.AttendanceRecords.Add(new AttendanceRecord { EmployeeId = req.EmployeeId, Date = date, Status = status });
            else existing.Status = status;
        }
        await _db.SaveChangesAsync(ct);
        return Ok(new { count = reqs.Count });
    }
}
