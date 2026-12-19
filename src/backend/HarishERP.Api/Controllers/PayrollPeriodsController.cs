using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/payroll-periods")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("payroll")]
public sealed class PayrollPeriodsController : ControllerBase
{
    private readonly AppDbContext _db;
    public PayrollPeriodsController(AppDbContext db) => _db = db;
    [RequirePermission("payroll.view")]
    [HttpGet] public async Task<ActionResult<List<PayrollPeriod>>> List(CancellationToken ct) => Ok(await _db.PayrollPeriods.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).ToListAsync(ct));
    [RequirePermission("payroll.prepare")]
    [HttpPost] public async Task<ActionResult<PayrollPeriod>> Create([FromBody] PayrollPeriod req, CancellationToken ct)
    {
        var year = req.Year == 0 ? DateTime.UtcNow.Year : req.Year;
        var month = req.Month == 0 ? DateTime.UtcNow.Month : req.Month;
        if (year is < 2000 or > 2100) return BadRequest(new { error = "Year must be between 2000 and 2100." });
        if (month is < 1 or > 12) return BadRequest(new { error = "Month must be between 1 and 12." });
        var status = (req.Status ?? "open").Trim().ToLowerInvariant();
        if (status is not ("open" or "closed")) return BadRequest(new { error = "Status must be open or closed." });
        if (await _db.PayrollPeriods.AnyAsync(p => p.Year == year && p.Month == month, ct))
            return BadRequest(new { error = $"Payroll period {year}-{month:00} already exists." });
        var p = new PayrollPeriod { Year = year, Month = month, StartDate = req.StartDate, EndDate = req.EndDate, Status = status };
        _db.PayrollPeriods.Add(p);
        await _db.SaveChangesAsync(ct);
        return Ok(p);
    }

    [RequirePermission("payroll.prepare")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePayrollPeriodRequest req, CancellationToken ct)
    {
        var p = await _db.PayrollPeriods.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (status is not ("open" or "closed")) return BadRequest(new { error = "Status must be open or closed." });
            p.Status = status;
        }
        if (req.StartDate is { } start) p.StartDate = start;
        if (req.EndDate is { } end) p.EndDate = end;
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }

    [RequirePermission("payroll.prepare")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await _db.PayrollPeriods.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        _db.PayrollPeriods.Remove(p);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}

public record UpdatePayrollPeriodRequest(string? Status = null, DateTime? StartDate = null, DateTime? EndDate = null);