using System.Security.Claims;
using System.Text.Json;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

// Tenant-owned scoped configuration. Platform defaults are seeded and read-only here.
[ApiController]
[Route("api/configurations")]
[Authorize]
public sealed class ConfigurationsController(
    IConfigurationResolver resolver,
    AppDbContext db,
    ITenantContext tenants,
    IConfiguration configuration) : ControllerBase
{
    // Resolved values after precedence: platform < country < industry < tenant < company
    // < branch < user. Each value reports which scope supplied it.
    [HttpGet]
    public async Task<ActionResult<IReadOnlyDictionary<string, ConfigurationValueDto>>> Resolve(CancellationToken ct)
    {
        var context = await BuildContextAsync(ct);
        return Ok(await resolver.ResolveAsync(context, ct));
    }

    [HttpGet("entries")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<List<ConfigurationEntryDto>>> Entries(
        [FromQuery] string? scope = null, [FromQuery] string? key = null, CancellationToken ct = default)
    {
        var query = db.ConfigurationEntries.AsQueryable();
        if (!string.IsNullOrWhiteSpace(scope)) query = query.Where(e => e.Scope == scope);
        if (!string.IsNullOrWhiteSpace(key)) query = query.Where(e => e.Key == key);

        var entries = await query.OrderBy(e => e.Key).ThenBy(e => e.Scope)
            .Select(e => new { e.Id, e.Scope, e.ScopeRef, e.Key, e.ValueJson, e.IsActive })
            .ToListAsync(ct);

        return Ok(entries.Select(e => new ConfigurationEntryDto(
            e.Id, e.Scope, e.ScopeRef, e.Key, Parse(e.ValueJson), e.IsActive)).ToList());
    }

    [HttpPut("entries")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<ConfigurationEntryDto>> Set(
        [FromBody] SetConfigurationRequest req, CancellationToken ct)
    {
        var scope = (req.Scope ?? ConfigurationScopes.Tenant).Trim().ToLowerInvariant();
        if (!ConfigurationScopes.Order.Contains(scope))
            return BadRequest(new { error = "Unknown scope" });
        if (scope == ConfigurationScopes.Platform)
            return BadRequest(new { error = "Platform defaults are managed by the platform, not by a tenant" });
        if (string.IsNullOrWhiteSpace(req.Key))
            return BadRequest(new { error = "Key required" });
        if (req.Value.ValueKind == JsonValueKind.Undefined)
            return BadRequest(new { error = "Value required" });
        if (scope == ConfigurationScopes.Tenant)
        {
            var tenantKey = tenants.TenantKey;
            if (tenantKey is not null)
            {
                if (string.IsNullOrWhiteSpace(req.ScopeRef)) req.ScopeRef = tenantKey;
                else if (!string.Equals(req.ScopeRef, tenantKey, StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { error = "Tenant scope must target the caller's tenant" });
            }
        }
        if (scope != ConfigurationScopes.Tenant && scope != ConfigurationScopes.Platform &&
            string.IsNullOrWhiteSpace(req.ScopeRef))
            return BadRequest(new { error = "ScopeRef required for this scope" });

        var key = req.Key.Trim();
        var existing = await db.ConfigurationEntries.FirstOrDefaultAsync(
            e => e.Scope == scope && e.ScopeRef == req.ScopeRef && e.Key == key, ct);
        var oldValue = existing?.ValueJson;
        var action = existing is null ? "created" : "updated";

        if (existing is null)
        {
            existing = new ConfigurationEntry
            {
                Scope = scope,
                ScopeRef = req.ScopeRef,
                Key = key,
                ValueJson = req.Value.GetRawText(),
                IsActive = req.IsActive
            };
            db.ConfigurationEntries.Add(existing);
        }
        else
        {
            existing.ValueJson = req.Value.GetRawText();
            existing.IsActive = req.IsActive;
        }

        db.ConfigurationHistory.Add(new ConfigurationHistory
        {
            EntryId = existing.Id,
            Scope = scope,
            ScopeRef = req.ScopeRef,
            Key = key,
            Action = action,
            OldValueJson = oldValue,
            NewValueJson = existing.ValueJson,
            ChangedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            ChangedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        ConfigurationResolver.Invalidate();

        return Ok(new ConfigurationEntryDto(existing.Id, existing.Scope, existing.ScopeRef,
            existing.Key, Parse(existing.ValueJson), existing.IsActive));
    }

    [HttpDelete("entries/{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var entry = await db.ConfigurationEntries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entry is null) return NotFound();
        if (entry.Scope == ConfigurationScopes.Platform)
            return BadRequest(new { error = "Platform defaults cannot be changed from a tenant" });

        entry.IsActive = false;
        db.ConfigurationHistory.Add(new ConfigurationHistory
        {
            EntryId = entry.Id,
            Scope = entry.Scope,
            ScopeRef = entry.ScopeRef,
            Key = entry.Key,
            Action = "deactivated",
            OldValueJson = entry.ValueJson,
            ChangedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
            ChangedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        ConfigurationResolver.Invalidate();
        return NoContent();
    }

    [HttpGet("history")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<List<ConfigurationHistoryDto>>> History(
        [FromQuery] string? key = null, [FromQuery] int take = 100, CancellationToken ct = default)
    {
        take = Math.Clamp(take, 1, 500);
        var query = db.ConfigurationHistory.AsQueryable();
        if (!string.IsNullOrWhiteSpace(key)) query = query.Where(h => h.Key == key);

        return Ok(await query.OrderByDescending(h => h.ChangedAtUtc).Take(take)
            .Select(h => new ConfigurationHistoryDto(h.Id, h.Key, h.Scope, h.ScopeRef, h.Action,
                h.OldValueJson, h.NewValueJson, h.ChangedByUserId, h.ChangedAtUtc))
            .ToListAsync(ct));
    }

    private async Task<ConfigurationContext> BuildContextAsync(CancellationToken ct)
    {
        var companyId = await db.BusinessProfiles.OrderBy(p => p.Id)
            .Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);

        return new ConfigurationContext(
            CountryCode: configuration["Localization:Country"] ?? "IN",
            IndustryKey: configuration["Tenancy:IndustryKey"],
            CompanyId: companyId?.ToString(),
            BranchId: tenants.BranchId,
            UserId: User.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    private static JsonElement Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "null" : json).RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonDocument.Parse("null").RootElement.Clone();
        }
    }
}
