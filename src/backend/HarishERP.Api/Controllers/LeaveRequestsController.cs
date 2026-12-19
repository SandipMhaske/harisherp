using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/leave-requests")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class LeaveRequestsController(AppDbContext db, IErpPolicyService? policies = null) : ControllerBase
{
    private readonly AppDbContext _db = db;
    private async Task<HrPolicy> HrPolicyAsync(CancellationToken ct) =>
        (policies is null ? ErpPolicies.Defaults : await policies.GetAsync(ct)).Hr;

    [RequirePermission("leave.view")]
    [HttpGet] public async Task<ActionResult<List<LeaveRequest>>> List(CancellationToken ct) => Ok(await _db.LeaveRequests.OrderByDescending(l => l.CreatedAtUtc).ToListAsync(ct));

    [RequirePermission("leave.apply")]
    [HttpPost] public async Task<ActionResult<LeaveRequest>> Create([FromBody] LeaveRequest req, CancellationToken ct)
    {
        var policy = await HrPolicyAsync(ct);
        var (l, error) = await LeavePolicy.PrepareCreateAsync(_db, req, policy, ct);
        if (error is not null) return BadRequest(new { error });
        _db.LeaveRequests.Add(l!);
        await _db.SaveChangesAsync(ct);
        return Ok(l);
    }

    [RequirePermission("leave.approve")]
    [HttpPut("{id:guid}")] public async Task<IActionResult> Update(Guid id, [FromBody] LeaveRequest req, CancellationToken ct)
    {
        if (req.Status is not (null or "pending" or "approved" or "rejected"))
            return BadRequest(new { error = "Status must be pending, approved or rejected." });
        var l = await _db.LeaveRequests.FindAsync(new object[] { id }, ct);
        if (l is null) return NotFound();
        if (l.Status != "pending" && req.Status is not null && req.Status != l.Status)
            return BadRequest(new { error = "Only pending leave requests can be approved or rejected." });
        if (l.Status != "pending")
            return BadRequest(new { error = "Only pending leave requests can be updated." });

        if (req.Status == "approved")
        {
            var policy = await HrPolicyAsync(ct);
            var error = await LeavePolicy.ConsumeBalanceAsync(_db, l, policy, ct);
            if (error is not null) return BadRequest(new { error });
        }
        if (req.Status is not null) l.Status = req.Status;
        if (req.Reason is not null) l.Reason = req.Reason.Trim();
        await _db.SaveChangesAsync(ct);
        return Ok(l);
    }

    [RequirePermission("leave.apply")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var l = await _db.LeaveRequests.FindAsync(new object[] { id }, ct);
        if (l is null) return NotFound();
        if (l.Status != "pending") return BadRequest(new { error = "Only pending leave requests can be deleted." });
        _db.LeaveRequests.Remove(l); await _db.SaveChangesAsync(ct); return NoContent();
    }
}
