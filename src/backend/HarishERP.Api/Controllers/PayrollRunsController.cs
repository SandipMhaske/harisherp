using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/payroll-runs")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("payroll")]
public sealed class PayrollRunsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IErpPolicyService? _policies;
    public PayrollRunsController(AppDbContext db, IErpPolicyService? policies = null) { _db = db; _policies = policies; }

    [RequirePermission("payroll.view")]
    [HttpGet] public async Task<ActionResult<List<PayrollRun>>> List([FromQuery] Guid? periodId, CancellationToken ct)
    {
        var q = _db.PayrollRuns.AsQueryable();
        if (periodId.HasValue) q = q.Where(r => r.PayrollPeriodId == periodId.Value);
        return Ok(await q.OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct));
    }

    [RequirePermission("payroll.prepare")]
    [HttpPost] public async Task<ActionResult<PayrollRun>> Create([FromBody] PayrollRun req, CancellationToken ct)
    {
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollRun>(_db, Request, "payroll-run", ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var r = new PayrollRun { PayrollPeriodId = req.PayrollPeriodId, Status = req.Status ?? "draft" };
        _db.PayrollRuns.Add(r);
        return await FinancialIdempotency.SaveReplayableAsync(_db, hash, "payroll-run", r, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.prepare")]
    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken ct)
    {
        var kind = $"payroll-run-submit:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollRun>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);
        var r = await _db.PayrollRuns.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.Status is "approved" or "finalized") return BadRequest(new { error = "Payroll run already approved/finalized" });
        r.Status = "submitted";
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, r, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var kind = $"payroll-run-approve:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollRun>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var r = await _db.PayrollRuns.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.Status == "finalized") return BadRequest(new { error = "Finalized payroll runs cannot be approved again." });
        var policy = (_policies is null ? ErpPolicies.Defaults : await _policies.GetAsync(ct)).Hr;
        if (policy.RequireSubmittedRunBeforeApproval && r.Status != "submitted")
            return BadRequest(new { error = "Submit the payroll run before approval." });
        r.Status = "approved"; r.ApprovedAt = DateTime.UtcNow;
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, r, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        var kind = $"payroll-run-reject:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollRun>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);
        var r = await _db.PayrollRuns.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.Status == "finalized") return BadRequest(new { error = "Cannot reject finalized payroll" });
        r.Status = "draft"; r.ApprovedAt = null;
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, r, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.approve")]
    [HttpPost("{id:guid}/finalize")]
    public async Task<IActionResult> Finalize(Guid id, CancellationToken ct)
    {
        var kind = $"payroll-run-finalize:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollRun>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var r = await _db.PayrollRuns.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.Status is not ("approved" or "finalized"))
            return BadRequest(new { error = "Only approved payroll runs can be finalized." });
        r.Status = "finalized"; r.FinalizedAt = DateTime.UtcNow;
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, r, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.prepare")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var r = await _db.PayrollRuns.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.Status == "finalized") return BadRequest(new { error = "Cannot delete finalized payroll" });
        _db.PayrollRuns.Remove(r);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
