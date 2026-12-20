using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/self")]
[Authorize]
[RequireModule("hr")]
public sealed class SelfController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IErpPolicyService? _policies;

    public SelfController(AppDbContext db, IErpPolicyService? policies = null)
    {
        _db = db;
        _policies = policies;
    }

    private Guid? CurrentEmployeeId() =>
        Guid.TryParse(User.FindFirst("employee_id")?.Value, out var id) ? id : null;

    [RequirePermission("self.view")]
    [HttpGet]
    public async Task<IActionResult> Me([FromQuery] Guid? employeeId, CancellationToken ct)
    {
        if (CurrentEmployeeId() is not { } ownId) return Forbid();
        if (employeeId.HasValue && employeeId.Value != ownId) return Forbid();

        var emp = await _db.Employees.FindAsync(new object[] { ownId }, ct);
        if (emp is null) return NotFound();
        var leaves = await _db.LeaveRequests.Where(l => l.EmployeeId == ownId).ToListAsync(ct);
        var attendance = await _db.AttendanceRecords.Where(a => a.EmployeeId == ownId).ToListAsync(ct);
        return Ok(new { employee = emp, leaves, attendance });
    }

    [RequirePermission("self.leave")]
    [HttpPost("leave")]
    public async Task<IActionResult> ApplyLeave([FromBody] LeaveRequest req, CancellationToken ct)
    {
        if (CurrentEmployeeId() is not { } ownId) return Forbid();
        req.EmployeeId = ownId;
        var policy = (_policies is null ? ErpPolicies.Defaults : await _policies.GetAsync(ct)).Hr;
        var (leave, error) = await LeavePolicy.PrepareCreateAsync(_db, req, policy, ct);
        if (error is not null) return BadRequest(new { error });
        _db.LeaveRequests.Add(leave!);
        await _db.SaveChangesAsync(ct);
        return Ok(leave);
    }
}
