using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/payroll-settlements")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("payroll")]
public sealed class PayrollSettlementsController : ControllerBase
{
    private static readonly string[] Statuses = ["draft", "approved", "paid", "cancelled"];
    private readonly AppDbContext _db;
    public PayrollSettlementsController(AppDbContext db) { _db = db; }

    [RequirePermission("payroll.view")]
    [HttpGet] public async Task<ActionResult<List<PayrollSettlement>>> List(CancellationToken ct) => Ok(await _db.PayrollSettlements.OrderByDescending(s => s.CreatedAtUtc).ToListAsync(ct));

    [RequirePermission("payroll.prepare")]
    [HttpPost]
    public async Task<ActionResult<PayrollSettlement>> Create([FromBody] PayrollSettlement req, CancellationToken ct)
    {
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollSettlement>(_db, Request, "payroll-settlement", ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        if (req.EmployeeId == Guid.Empty) return BadRequest(new { error = "Employee is required." });
        if (req.Amount <= 0) return BadRequest(new { error = "Settlement amount must be greater than zero." });
        var status = (req.Status ?? "draft").Trim().ToLowerInvariant();
        if (!Statuses.Contains(status)) return BadRequest(new { error = "Status must be draft, approved, paid or cancelled." });

        var settlement = new PayrollSettlement
        {
            EmployeeId = req.EmployeeId,
            SeparationDate = (req.SeparationDate == default ? DateTime.UtcNow.Date : req.SeparationDate).Date,
            Amount = Math.Round(req.Amount, 2),
            Status = status,
            Note = (req.Note ?? "").Trim()
        };
        _db.PayrollSettlements.Add(settlement);
        return await FinancialIdempotency.SaveReplayableAsync(_db, hash, "payroll-settlement", settlement, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.prepare")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] PayrollSettlement req, CancellationToken ct)
    {
        var kind = $"payroll-settlement-update:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<PayrollSettlement>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var s = await _db.PayrollSettlements.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (s.Status == "paid") return BadRequest(new { error = "Paid settlements cannot be edited." });
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!Statuses.Contains(status)) return BadRequest(new { error = "Status must be draft, approved, paid or cancelled." });
            s.Status = status;
        }
        if (req.Amount < 0) return BadRequest(new { error = "Settlement amount cannot be negative." });
        if (req.Amount > 0) s.Amount = Math.Round(req.Amount, 2);
        if (req.SeparationDate != default) s.SeparationDate = req.SeparationDate.Date;
        s.Note = req.Note ?? s.Note;
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, s, dto => Ok(dto), ct);
    }

    [RequirePermission("payroll.prepare")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.PayrollSettlements.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (s.Status == "paid") return BadRequest(new { error = "Paid settlements cannot be deleted." });
        _db.PayrollSettlements.Remove(s); await _db.SaveChangesAsync(ct); return NoContent();
    }
}
