using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("clients")]
public sealed class ProjectsController : ControllerBase
{
    private static readonly string[] ProjectStatuses = ["active", "on-hold", "completed", "cancelled"];
    private static readonly string[] TaskStatuses = ["todo", "doing", "done"];
    private readonly AppDbContext _db;
    public ProjectsController(AppDbContext db) => _db = db;

    [HttpGet] public async Task<IActionResult> List(CancellationToken ct) => Ok(await _db.Projects.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Project req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Project name is required." });
        var status = (req.Status ?? "active").Trim().ToLowerInvariant();
        if (!ProjectStatuses.Contains(status)) return BadRequest(new { error = "Status must be active, on-hold, completed or cancelled." });
        if (req.StartDate.HasValue && req.DueDate.HasValue && req.DueDate.Value.Date < req.StartDate.Value.Date)
            return BadRequest(new { error = "Due date must be on or after start date." });
        var project = new Project
        {
            Name = req.Name.Trim(),
            ClientId = req.ClientId,
            Status = status,
            StartDate = req.StartDate?.Date,
            DueDate = req.DueDate?.Date
        };
        _db.Projects.Add(project);
        await _db.SaveChangesAsync(ct);
        return Ok(project);
    }

    [HttpGet("{id:guid}/tasks")] public async Task<IActionResult> Tasks(Guid id, CancellationToken ct) => Ok(await _db.ProjectTasks.Where(t => t.ProjectId == id).OrderBy(t => t.DueDate).ToListAsync(ct));

    [HttpPost("{id:guid}/tasks")]
    public async Task<IActionResult> AddTask(Guid id, [FromBody] ProjectTask req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { error = "Task title is required." });
        if (!await _db.Projects.AnyAsync(p => p.Id == id, ct)) return NotFound(new { error = "Project not found." });
        var status = (req.Status ?? "todo").Trim().ToLowerInvariant();
        if (!TaskStatuses.Contains(status)) return BadRequest(new { error = "Task status must be todo, doing or done." });
        var task = new ProjectTask
        {
            ProjectId = id,
            Title = req.Title.Trim(),
            Status = status,
            Assignee = string.IsNullOrWhiteSpace(req.Assignee) ? null : req.Assignee.Trim(),
            DueDate = req.DueDate?.Date
        };
        _db.ProjectTasks.Add(task);
        await _db.SaveChangesAsync(ct);
        return Ok(task);
    }

    [HttpPost("{id:guid}/tasks/{taskId:guid}/status")]
    public async Task<IActionResult> TaskStatus(Guid id, Guid taskId, [FromBody] StatusReq req, CancellationToken ct)
    {
        var t = await _db.ProjectTasks.FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == id, ct);
        if (t is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!TaskStatuses.Contains(status)) return BadRequest(new { error = "Task status must be todo, doing or done." });
            t.Status = status;
        }
        await _db.SaveChangesAsync(ct);
        return Ok(t);
    }

    [HttpGet("timesheets")] public async Task<IActionResult> Timesheets([FromQuery] Guid? projectId, CancellationToken ct) { var q = _db.TimesheetEntries.AsQueryable(); if (projectId.HasValue) q = q.Where(t => t.ProjectId == projectId.Value); return Ok(await q.OrderByDescending(t => t.Date).ToListAsync(ct)); }

    [HttpPost("timesheets")]
    public async Task<IActionResult> AddTimesheet([FromBody] TimesheetEntry req, CancellationToken ct)
    {
        if (req.ProjectId.HasValue && !await _db.Projects.AnyAsync(p => p.Id == req.ProjectId.Value, ct))
            return BadRequest(new { error = "Project not found." });
        if (req.Hours <= 0 || req.Hours > 24) return BadRequest(new { error = "Hours must be greater than zero and at most 24." });
        var entry = new TimesheetEntry
        {
            ProjectId = req.ProjectId,
            TaskId = req.TaskId,
            EmployeeId = req.EmployeeId,
            Date = (req.Date == default ? DateTime.UtcNow.Date : req.Date).Date,
            Hours = Math.Round(req.Hours, 2),
            Notes = (req.Notes ?? "").Trim()
        };
        _db.TimesheetEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return Ok(entry);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateProject(Guid id, [FromBody] Project req, CancellationToken ct)
    {
        var p = await _db.Projects.FindAsync([id], ct);
        if (p is null) return NotFound();
        if (req.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Project name is required." });
            p.Name = req.Name.Trim();
        }
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!ProjectStatuses.Contains(status)) return BadRequest(new { error = "Status must be active, on-hold, completed or cancelled." });
            p.Status = status;
        }
        if (req.DueDate.HasValue) p.DueDate = req.DueDate.Value.Date;
        p.ClientId = req.ClientId ?? p.ClientId;
        if (p.StartDate.HasValue && p.DueDate.HasValue && p.DueDate.Value.Date < p.StartDate.Value.Date)
            return BadRequest(new { error = "Due date must be on or after start date." });
        await _db.SaveChangesAsync(ct);
        return Ok(p);
    }

    [HttpPut("{id:guid}/tasks/{taskId:guid}")]
    public async Task<IActionResult> UpdateTask(Guid id, Guid taskId, [FromBody] ProjectTask req, CancellationToken ct)
    {
        var t = await _db.ProjectTasks.FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == id, ct);
        if (t is null) return NotFound();
        if (req.Title is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { error = "Task title is required." });
            t.Title = req.Title.Trim();
        }
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!TaskStatuses.Contains(status)) return BadRequest(new { error = "Task status must be todo, doing or done." });
            t.Status = status;
        }
        t.Assignee = req.Assignee ?? t.Assignee;
        if (req.DueDate.HasValue) t.DueDate = req.DueDate.Value.Date;
        await _db.SaveChangesAsync(ct);
        return Ok(t);
    }

    [HttpDelete("timesheets/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> DeleteTimesheet(Guid id, CancellationToken ct)
    {
        var t = await _db.TimesheetEntries.FindAsync([id], ct);
        if (t is null) return NotFound();
        _db.TimesheetEntries.Remove(t);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    public sealed record StatusReq(string? Status);
}
