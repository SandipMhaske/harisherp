using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/payslips")]
[Authorize]
[RequireModule("payroll")]
public sealed class PayslipsController : ControllerBase
{
    private readonly AppDbContext _db;
    public PayslipsController(AppDbContext db) { _db = db; }

    [RequirePermission("payroll.view")]
    [HttpGet] public async Task<ActionResult<List<Payslip>>> List([FromQuery] Guid? runId, CancellationToken ct)
    {
        var q = _db.Payslips.AsQueryable();
        if (runId.HasValue) q = q.Where(p => p.PayrollRunId == runId.Value);
        return Ok(await q.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct));
    }

    [RequirePermission("payroll.prepare")]
    [HttpPost("generate/{runId:guid}")]
    public async Task<ActionResult<List<Payslip>>> Generate(Guid runId, CancellationToken ct)
    {
        var kind = $"payslip-generate:{runId}";
        var (hash, replay) = await FinancialIdempotency.BeginAsync<List<Payslip>>(_db, Request, kind, ct);
        if (hash is null) return BadRequest(new { error = "Idempotency-Key header required" });
        if (replay is not null) return Ok(replay);

        var run = await _db.PayrollRuns.FindAsync(new object[] { runId }, ct);
        if (run is null) return NotFound();
        if (run.Status == "finalized") return BadRequest(new { error = "Cannot regenerate a finalized payroll run" });

        var period = await _db.PayrollPeriods.FindAsync(new object[] { run.PayrollPeriodId }, ct);
        var paidDays = period?.Year > 0 ? DateTime.DaysInMonth(period.Year, period.Month) : DateTime.DaysInMonth(DateTime.UtcNow.Year, DateTime.UtcNow.Month);
        var emps = await _db.Employees.Where(e => e.Active).ToListAsync(ct);
        var departments = await _db.Departments.ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var designations = await _db.Designations.ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var rules = await _db.StatutoryRules.Where(r => r.Active).ToListAsync(ct);

        _db.Payslips.RemoveRange(await _db.Payslips.Where(p => p.PayrollRunId == runId).ToListAsync(ct));
        var created = new List<Payslip>();
        foreach (var e in emps)
        {
            var calc = PayrollStatutoryCalculator.Calculate(e, rules);
            var p = new Payslip
            {
                PayrollRunId = runId,
                EmployeeId = e.Id,
                EmployeeName = e.Name,
                Department = e.DepartmentId.HasValue && departments.TryGetValue(e.DepartmentId.Value, out var dn) ? dn : "",
                Designation = e.DesignationId.HasValue && designations.TryGetValue(e.DesignationId.Value, out var dg) ? dg : "",
                PaidDays = paidDays,
                Gross = calc.Gross,
                Deductions = calc.Deductions,
                Net = calc.Net,
                PfEmployee = calc.PfEmployee,
                PfEmployer = calc.PfEmployer,
                EsiEmployee = calc.EsiEmployee,
                EsiEmployer = calc.EsiEmployer,
                ProfessionalTax = calc.ProfessionalTax,
                Tds = calc.Tds,
                OtherDeductions = calc.OtherDeductions,
                BreakdownJson = calc.BreakdownJson
            };
            _db.Payslips.Add(p);
            created.Add(p);
        }

        run.TotalGrossEarnings = created.Sum(p => p.Gross);
        run.TotalDeductions = created.Sum(p => p.Deductions);
        run.TotalNetPay = created.Sum(p => p.Net);

        return await FinancialIdempotency.SaveReplayableAsync(_db, hash, kind, created, dto => Ok(dto), ct);
    }
}
