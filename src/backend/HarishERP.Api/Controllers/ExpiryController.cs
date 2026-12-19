using HarishERP.Api.Authorization;
using System.Globalization;
using System.Text.Json;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/expiry")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("batches")]
public sealed class ExpiryController : ControllerBase
{
    private readonly AppDbContext _db;
    public ExpiryController(AppDbContext db) => _db = db;

    // Bell feed: same filters as the legacy App.jsx notification centre (UTC date,
    // quarantined batches still count, blocked/depleted/dateless do not).
    [HttpGet("alerts")]
    public async Task<ActionResult<object>> Alerts([FromQuery] int? warningDays, CancellationToken ct)
    {
        var setting = await _db.ApplicationSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "expirySettings", ct);
        var (enabled, configuredDays) = ReadSettings(setting?.Value);
        var days = warningDays ?? configuredDays;
        if (!enabled) return Ok(new { expired = Array.Empty<object>(), expiring = Array.Empty<object>(), expiredCount = 0, expiringCount = 0, warningDays = days });

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var batches = await _db.ProductBatches.AsNoTracking().ToListAsync(ct);
        var expired = new List<ExpiryAlertDto>();
        var expiring = new List<ExpiryAlertDto>();
        foreach (var b in batches)
        {
            if (b.AvailableQty <= 0 || b.Blocked || b.ExpiryDate is null) continue;
            var exp = b.ExpiryDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var left = ExpiryCalculator.DaysLeft(exp, today);
            if (left is null) continue;
            var alert = new ExpiryAlertDto(b.Id, b.BatchNumber, exp, b.AvailableQty);
            if (left < 0) expired.Add(alert);
            else if (left <= Math.Max(0, days)) expiring.Add(alert);
        }
        return Ok(new { expired, expiring, expiredCount = expired.Count, expiringCount = expiring.Count, warningDays = days });
    }

    private static (bool Enabled, int WarningDays) ReadSettings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (true, 30);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return (true, 30);
            var enabled = !(root.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.False);
            var days = 30;
            if (root.TryGetProperty("warningDays", out var w))
            {
                if (w.TryGetInt32(out var n)) days = n;
                else if (w.ValueKind == JsonValueKind.String && int.TryParse(w.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) days = parsed;
            }
            return (enabled, days);
        }
        catch (JsonException) { return (true, 30); }
    }
}

public record ExpiryAlertDto(Guid Id, string BatchNumber, string ExpiryDate, decimal AvailableQty);
