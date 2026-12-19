using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/advances")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class AdvancesController(AppDbContext db, IErpPolicyService? policies = null) : ControllerBase
{
    private static readonly string[] Statuses = ["pending", "approved", "rejected", "active", "closed"];

    private readonly AppDbContext _db = db;
    private async Task<HrPolicy> HrPolicyAsync(CancellationToken ct) =>
        (policies is null ? ErpPolicies.Defaults : await policies.GetAsync(ct)).Hr;

    [RequirePermission("advance.view")]
    [HttpGet] public async Task<ActionResult<List<Advance>>> List(CancellationToken ct) => Ok(await _db.Advances.OrderByDescending(a => a.Date).ToListAsync(ct));
    [RequirePermission("advance.record")]
    [HttpPost]
    public async Task<ActionResult<Advance>> Create([FromBody] Advance req, CancellationToken ct)
    {
        if (req.EmployeeId == Guid.Empty) return BadRequest(new { error = "Choose an employee." });
        if (req.Amount <= 0) return BadRequest(new { error = "Advance amount must be greater than zero." });
        var policy = await HrPolicyAsync(ct);
        if (policy.MaxOutstandingAdvancesPerEmployee > 0)
        {
            var open = await _db.Advances.CountAsync(a =>
                a.EmployeeId == req.EmployeeId && a.Status != "rejected" && a.Status != "closed", ct);
            if (open >= policy.MaxOutstandingAdvancesPerEmployee)
                return BadRequest(new { error = $"Employee already has {open} open advance(s); the limit is {policy.MaxOutstandingAdvancesPerEmployee}." });
        }
        if (policy.MaxAdvancePercentOfMonthlySalary > 0)
        {
            var salary = await _db.Employees.Where(e => e.Id == req.EmployeeId)
                .Select(e => (decimal?)e.MonthlySalary).FirstOrDefaultAsync(ct);
            if (salary is > 0 && req.Amount > salary.Value * policy.MaxAdvancePercentOfMonthlySalary / 100m)
                return BadRequest(new { error = $"Advance cannot exceed {policy.MaxAdvancePercentOfMonthlySalary:0.##}% of monthly salary." });
        }
        var advance = new Advance
        {
            EmployeeId = req.EmployeeId,
            Amount = Math.Round(req.Amount, 2),
            Date = req.Date == default ? DateTime.UtcNow.Date : req.Date.Date,
            Status = "pending",
            RepaidAmount = 0
        };
        _db.Advances.Add(advance);
        await _db.SaveChangesAsync(ct);
        return Ok(advance);
    }

    [RequirePermission("advance.approve")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAdvanceRequest req, CancellationToken ct)
    {
        var a = await _db.Advances.FindAsync(new object[] { id }, ct);
        if (a is null) return NotFound();
        var amount = req.Amount is { } requestedAmount ? Math.Round(requestedAmount, 2) : a.Amount;
        var repaid = req.RepaidAmount is { } requestedRepaid ? Math.Round(requestedRepaid, 2) : a.RepaidAmount;
        if (amount <= 0) return BadRequest(new { error = "Advance amount must be greater than zero." });
        if (repaid < 0) return BadRequest(new { error = "Repaid amount cannot be negative." });
        if (repaid > amount) return BadRequest(new { error = "Repaid amount cannot exceed the advance amount." });
        if (req.Amount is not null) a.Amount = amount;
        if (req.Date is { } date) a.Date = date.Date;
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!Statuses.Contains(status)) return BadRequest(new { error = "Status must be pending, approved, rejected, active or closed." });
            a.Status = status;
        }
        if (req.RepaidAmount is not null) a.RepaidAmount = repaid;
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, outstanding = Outstanding(a) });
    }

    [RequirePermission("advance.record")]
    [HttpPost("{id:guid}/repayments")]
    public async Task<IActionResult> Repay(Guid id, [FromBody] AdvanceRepaymentRequest req, CancellationToken ct)
    {
        var a = await _db.Advances.FindAsync(new object[] { id }, ct);
        if (a is null) return NotFound();
        if (req.Date is null) return BadRequest(new { error = "date (YYYY-MM-DD) required" });
        var policy = await HrPolicyAsync(ct);
        if (policy.RequireApprovedAdvanceForRepayment && a.Status is not ("approved" or "active"))
            return BadRequest(new { error = "Only approved or active advances can be repaid." });
        var amount = Math.Round(req.Amount, 2);
        if (amount <= 0) return BadRequest(new { error = "Repayment amount must be greater than zero" });
        var outstanding = Outstanding(a);
        if (amount > outstanding + 0.01m)
            return BadRequest(new { error = $"Repayment exceeds outstanding balance ({outstanding})" });

        // shortcut: repayments are aggregated into RepaidAmount, no per-repayment history row yet;
        // add an AdvanceRepayment table when a UI needs a repayment ledger.
        a.RepaidAmount += amount;
        if (Outstanding(a) <= 0.01m) a.Status = "closed";
        else if (a.Status == "approved") a.Status = "active";
        await _db.SaveChangesAsync(ct);
        return Ok(new
        {
            success = true,
            outstanding = Outstanding(a),
            repayment = new { date = req.Date.Value.Date, amount, method = req.Method ?? "Bank Transfer", refNo = req.RefNo ?? "", note = req.Note ?? "" }
        });
    }

    [RequirePermission("advance.approve")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var a = await _db.Advances.FindAsync(new object[] { id }, ct);
        if (a is null) return NotFound();
        _db.Advances.Remove(a); await _db.SaveChangesAsync(ct); return NoContent();
    }

    private static decimal Outstanding(Advance a) => Math.Max(0, Math.Round(a.Amount - a.RepaidAmount, 2));
}

public record UpdateAdvanceRequest(decimal? Amount = null, DateTime? Date = null, string? Status = null, decimal? RepaidAmount = null);
public record AdvanceRepaymentRequest(decimal Amount, DateTime? Date = null, string? Method = null, string? RefNo = null, string? Note = null);
