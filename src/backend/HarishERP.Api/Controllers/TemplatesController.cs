using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/templates")]
[Authorize]
public sealed class TemplatesController : ControllerBase
{
    private readonly AppDbContext _db;
    public TemplatesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<TemplateDto>>> List(CancellationToken ct) =>
        Ok(await _db.Templates.OrderBy(t => t.Name).Select(t => new TemplateDto(t.Id, t.Name, t.Content, t.IsDefault)).ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<TemplateDto>> Create([FromBody] CreateTemplateRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var t = new Template { Name = req.Name.Trim(), Content = req.Content ?? "", IsDefault = req.IsDefault };
        _db.Templates.Add(t);
        await _db.SaveChangesAsync(ct);
        return Ok(new TemplateDto(t.Id, t.Name, t.Content, t.IsDefault));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var t = await _db.Templates.FindAsync(new object[] { id }, ct);
        if (t is null) return NotFound();
        _db.Templates.Remove(t);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}