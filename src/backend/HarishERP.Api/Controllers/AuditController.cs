using HarishERP.Api.Authorization;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

/// <summary>Read-only view of the append-only tenant audit trail, for Owner/Admin review.</summary>
[ApiController]
[Route("api/audit")]
[Authorize(Roles = "Owner,Admin")]
public sealed class AuditController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    public AuditController(AppDbContext db, ITenantContext tenant) { _db = db; _tenant = tenant; }

    [HttpGet]
    [RequirePermission("audit.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? action, [FromQuery] string? search,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);

        var tenantKey = _tenant.TenantKey;
        var shared = _tenant.SharedDatabase;
        var q = _db.AuditLogs.AsNoTracking().Where(x => shared
            ? x.TenantKey == tenantKey
            : tenantKey == null || x.TenantKey == null || x.TenantKey == tenantKey);
        if (!string.IsNullOrWhiteSpace(action))
        {
            var a = action.Trim();
            q = q.Where(x => x.Action.Contains(a));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(x => (x.UserName != null && x.UserName.Contains(s))
                || x.Resource.Contains(s)
                || (x.EntityId != null && x.EntityId.Contains(s)));
        }
        if (from.HasValue)
        {
            var f = from.Value.Date;
            q = q.Where(x => x.CreatedAtUtc >= f);
        }
        if (to.HasValue)
        {
            var t = to.Value.Date.AddDays(1);
            q = q.Where(x => x.CreatedAtUtc < t);
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.CreatedAtUtc,
                x.TenantKey,
                x.UserName,
                x.Role,
                x.Action,
                x.Resource,
                x.EntityId,
                x.StatusCode
            })
            .ToListAsync(ct);
        return Ok(new { items, totalCount = total, page, pageSize });
    }
}
