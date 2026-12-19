using HarishERP.Api.Authorization;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/delivery-persons")]
[Authorize]
[RequireModule("delivery")]
public sealed class DeliveryPersonsController : ControllerBase
{
    private readonly AppDbContext _db;
    public DeliveryPersonsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<DeliveryPersonDto>>> List(CancellationToken ct) =>
        Ok(await _db.DeliveryPersons.OrderBy(d => d.Name).Select(d => new DeliveryPersonDto(d.Id, d.Name, d.Phone, d.Active, d.EmployeeId, d.VehicleNo)).ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<DeliveryPersonDto>> Create([FromBody] CreateDeliveryPersonRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        if (req.EmployeeId.HasValue && !await _db.Employees.AnyAsync(e => e.Id == req.EmployeeId.Value, ct))
            return BadRequest(new { error = "Employee not found." });
        var d = new DeliveryPerson { Name = req.Name.Trim(), Phone = req.Phone ?? "", Active = req.Active, EmployeeId = req.EmployeeId, VehicleNo = req.VehicleNo ?? "" };
        _db.DeliveryPersons.Add(d);
        await _db.SaveChangesAsync(ct);
        return Ok(new DeliveryPersonDto(d.Id, d.Name, d.Phone, d.Active, d.EmployeeId, d.VehicleNo));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var d = await _db.DeliveryPersons.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        _db.DeliveryPersons.Remove(d);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
