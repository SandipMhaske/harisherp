using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/employees")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class EmployeesController : ControllerBase
{
    private readonly AppDbContext _db;
    public EmployeesController(AppDbContext db) => _db = db;

    [RequirePermission("staff.view")]
    [HttpGet]
    public async Task<ActionResult<List<Employee>>> List(CancellationToken ct) =>
        Ok(await _db.Employees.OrderBy(e => e.Name).ToListAsync(ct));

    [RequirePermission("staff.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Employee>> Get(Guid id, CancellationToken ct)
    {
        var e = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? NotFound() : Ok(e);
    }

    [RequirePermission("staff.edit")]
    [HttpPost]
    public async Task<ActionResult<Employee>> Create([FromBody] Employee req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        if (req.MonthlySalary < 0) return BadRequest(new { error = "Monthly salary cannot be negative." });
        var e = new Employee { Name = req.Name.Trim(), Phone = req.Phone, Role = req.Role, MonthlySalary = req.MonthlySalary, Doj = req.Doj, Active = req.Active, DepartmentId = req.DepartmentId, DesignationId = req.DesignationId, ShiftId = req.ShiftId };
        _db.Employees.Add(e);
        await _db.SaveChangesAsync(ct);
        return Ok(e);
    }

    [RequirePermission("staff.delete")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var e = await _db.Employees.FindAsync(new object[] { id }, ct);
        if (e is null) return NotFound();
        _db.Employees.Remove(e);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}