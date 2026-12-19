using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/leave-balances")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class LeaveBalancesController : ControllerBase
{
    private readonly AppDbContext _db;
    public LeaveBalancesController(AppDbContext db) => _db = db;
    [RequirePermission("leave.view")]
    [HttpGet] public async Task<ActionResult<List<LeaveBalance>>> List(CancellationToken ct) => Ok(await _db.LeaveBalances.ToListAsync(ct));
    [RequirePermission("leave.edit")]
    [HttpPost] public async Task<ActionResult<LeaveBalance>> Create([FromBody] LeaveBalance req, CancellationToken ct)
    {
        if (req.EmployeeId == Guid.Empty || req.LeaveTypeId == Guid.Empty)
            return BadRequest(new { error = "Employee and leave type are required." });
        if (req.Year <= 0) return BadRequest(new { error = "Year must be positive." });
        if (req.OpeningBalance < 0 || req.Accrued < 0 || req.CarryForward < 0 || req.Used < 0 || req.Adjusted < 0)
            return BadRequest(new { error = "Leave balance values cannot be negative." });
        if (await _db.LeaveBalances.AnyAsync(x =>
                x.EmployeeId == req.EmployeeId && x.LeaveTypeId == req.LeaveTypeId && x.Year == req.Year, ct))
            return BadRequest(new { error = "Leave balance already exists for this employee, leave type and year." });

        var l = new LeaveBalance
        {
            EmployeeId = req.EmployeeId,
            LeaveTypeId = req.LeaveTypeId,
            Year = req.Year,
            OpeningBalance = req.OpeningBalance,
            Accrued = req.Accrued,
            CarryForward = req.CarryForward,
            Used = req.Used,
            Adjusted = req.Adjusted,
            Balance = req.OpeningBalance + req.Accrued + req.CarryForward + req.Adjusted - req.Used
        };
        _db.LeaveBalances.Add(l);
        await _db.SaveChangesAsync(ct);
        return Ok(l);
    }
    [RequirePermission("leave.edit")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateLeaveBalanceRequest req, CancellationToken ct)
    {
        if ((req.OpeningBalance is < 0) || (req.Accrued is < 0) || (req.Used is < 0) ||
            (req.CarryForward is < 0) || (req.Adjusted is < 0))
            return BadRequest(new { error = "Leave balance values cannot be negative." });
        var l = await _db.LeaveBalances.FindAsync(new object[] { id }, ct);
        if (l is null) return NotFound();
        if (req.OpeningBalance is { } opening) l.OpeningBalance = opening;
        if (req.Accrued is { } accrued) l.Accrued = accrued;
        if (req.Used is { } used) l.Used = used;
        if (req.CarryForward is { } carryForward) l.CarryForward = carryForward;
        if (req.Adjusted is { } adjusted) l.Adjusted = adjusted;
        l.Balance = l.OpeningBalance + l.Accrued + l.CarryForward + l.Adjusted - l.Used;
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }
    [RequirePermission("leave.edit")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { var l = await _db.LeaveBalances.FindAsync(new object[] { id }, ct); if (l is null) return NotFound(); _db.LeaveBalances.Remove(l); await _db.SaveChangesAsync(ct); return NoContent(); }
}

public record UpdateLeaveBalanceRequest(decimal? OpeningBalance = null, decimal? Accrued = null, decimal? Used = null, decimal? CarryForward = null, decimal? Adjusted = null);