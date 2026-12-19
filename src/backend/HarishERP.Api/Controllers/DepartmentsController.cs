using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/departments")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("hr")]
public sealed class DepartmentsController : ControllerBase
{
    private readonly AppDbContext _db;
    public DepartmentsController(AppDbContext db) => _db = db;
    [RequirePermission("department.view")]
    [HttpGet] public async Task<ActionResult<List<Department>>> List(CancellationToken ct) => Ok(await _db.Departments.OrderBy(d => d.Name).ToListAsync(ct));
    [RequirePermission("department.edit")]
    [HttpPost] public async Task<ActionResult<Department>> Create([FromBody] Department req, CancellationToken ct) { if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(); var d = new Department { Name = req.Name.Trim() }; _db.Departments.Add(d); await _db.SaveChangesAsync(ct); return Ok(d); }
    [RequirePermission("department.edit")]
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { var d = await _db.Departments.FindAsync(new object[] { id }, ct); if (d is null) return NotFound(); _db.Departments.Remove(d); await _db.SaveChangesAsync(ct); return NoContent(); }
}