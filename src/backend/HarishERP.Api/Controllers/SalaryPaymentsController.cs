using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/salary-payments")]
[Authorize]
[RequireModule("payroll")]
public sealed class SalaryPaymentsController : ControllerBase
{
    private static readonly string[] PaymentStatuses = ["pending", "processing", "paid", "failed", "reversed"];

    private readonly AppDbContext _db;
    public SalaryPaymentsController(AppDbContext db) { _db = db; }

    [RequirePermission("payment.view")]
    [HttpGet] public async Task<ActionResult<List<SalaryPayment>>> List(CancellationToken ct) => Ok(await _db.SalaryPayments.OrderByDescending(s => s.Date).ToListAsync(ct));

    [RequirePermission("payment.record")]
    [HttpPost]
    public async Task<ActionResult<SalaryPayment>> Create([FromBody] SalaryPayment req, CancellationToken ct)
    {
        var (hash, replay) = await FinancialIdempotency.BeginAsync<SalaryPayment>(_db, Request, "salary-payment", ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        if (req.EmployeeId == Guid.Empty) return BadRequest(new { error = "Employee is required." });
        if (req.Amount <= 0) return BadRequest(new { error = "Payment amount must be greater than zero." });
        var status = (req.Status ?? "pending").Trim().ToLowerInvariant();
        if (!PaymentStatuses.Contains(status)) return BadRequest(new { error = "Invalid payment status" });
        var row = new SalaryPayment
        {
            EmployeeId = req.EmployeeId,
            PayrollRunId = req.PayrollRunId,
            Amount = Math.Round(req.Amount, 2),
            Date = (req.Date == default ? DateTime.UtcNow.Date : req.Date).Date,
            Mode = (req.Mode ?? "Bank Transfer").Trim(),
            Method = (req.Method ?? "Bank Transfer").Trim(),
            ReferenceNo = (req.ReferenceNo ?? "").Trim(),
            Status = status,
            NetPayable = Math.Round(req.NetPayable, 2)
        };
        _db.SalaryPayments.Add(row);
        return await FinancialIdempotency.SaveReplayableAsync(_db, hash, "salary-payment", row, dto => Ok(dto), ct);
    }

    [RequirePermission("payment.record")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateSalaryPaymentStatusRequest req, CancellationToken ct)
    {
        var kind = $"salary-payment-status:{id}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<SalaryPayment>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var s = await _db.SalaryPayments.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        if (req?.Status is null || !PaymentStatuses.Contains(req.Status)) return BadRequest(new { error = "Invalid payment status" });
        if (s.Status == "paid" && req.Status == "paid") return BadRequest(new { error = "Payment is already marked paid" });
        s.Status = req.Status;
        return await FinancialIdempotency.SaveReplayableActionAsync(_db, hash, kind, s, dto => Ok(dto), ct);
    }

    [RequirePermission("payment.record")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var s = await _db.SalaryPayments.FindAsync(new object[] { id }, ct);
        if (s is null) return NotFound();
        _db.SalaryPayments.Remove(s); await _db.SaveChangesAsync(ct); return NoContent();
    }
}

public sealed record UpdateSalaryPaymentStatusRequest(string? Status);
