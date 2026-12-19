using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/meta")]
[Authorize]
public sealed class MetaController : ControllerBase
{
    private static readonly HashSet<string> CounterPrefixes = new() { "CN", "INV", "EST", "BOS", "COMP", "DC", "PO", "SO", "RT", "RCP" };
    private static readonly Dictionary<string, string> InvoicePrefixByType = new()
    {
        ["tax-invoice"] = "INV", ["proforma"] = "EST", ["credit-note"] = "CN",
        ["bill-of-supply"] = "BOS", ["composition"] = "COMP", ["delivery-challan"] = "DC"
    };

    private readonly AppDbContext _db;
    public MetaController(AppDbContext db) => _db = db;

    [HttpGet("{key}")]
    public async Task<ActionResult<object>> Get(string key, CancellationToken ct)
    {
        if (TryCounterPrefix(key, out var prefix))
        {
            var (next, settings) = await NextCounterAsync(prefix, ct);
            return Ok(new { key, value = (next - 1).ToString(CultureInfo.InvariantCulture), next = FormatNumber(prefix, next, settings) });
        }
        var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
        // Unknown setting keys return 200 + empty value instead of 404
        // (frontend callers like /api/meta/expirySettings expect an object, not an error).
        if (s is null) return Ok(new { key, value = "" });
        return Ok(new { key = s.Key, value = s.Value });
    }

    [HttpPost("{key}")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<object>> Set(string key, [FromBody] MetaSetRequest req, CancellationToken ct)
    {
        var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
        if (s is null) { s = new ApplicationSetting { Key = key }; _db.ApplicationSettings.Add(s); }
        s.Value = req.Value ?? "";
        await _db.SaveChangesAsync(ct);
        return Ok(new { key = s.Key, value = s.Value });
    }

    [HttpPost("{key}/increment")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<object>> Increment(string key, CancellationToken ct)
    {
        if (TryCounterPrefix(key, out var prefix))
        {
            var (next, settings) = await NextCounterAsync(prefix, ct);
            var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
            if (s is null) { s = new ApplicationSetting { Key = key, Value = "0" }; _db.ApplicationSettings.Add(s); }
            s.Value = next.ToString(CultureInfo.InvariantCulture);
            await _db.SaveChangesAsync(ct);
            return Ok(new { key, value = FormatNumber(prefix, next, settings) });
        }
        var setting = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
        if (setting is null) { setting = new ApplicationSetting { Key = key, Value = "0" }; _db.ApplicationSettings.Add(setting); }
        if (!long.TryParse(setting.Value, out var n)) n = 0;
        n++;
        setting.Value = n.ToString();
        await _db.SaveChangesAsync(ct);
        return Ok(new { key = setting.Key, value = setting.Value });
    }

    private static bool TryCounterPrefix(string key, out string prefix)
    {
        prefix = key.StartsWith("counter_") ? key["counter_".Length..] : "";
        return CounterPrefixes.Contains(prefix);
    }

    private sealed record NumberSettings(int StartNumber, string Separator, int PadDigits, bool ShowFinYear, bool Random, int OfflineStart, int OfflineEnd);

    private static NumberSettings ReadNumberSettings(string? json)
    {
        var defaults = new NumberSettings(1, "/", 4, true, false, 0, 0);
        if (string.IsNullOrWhiteSpace(json)) return defaults;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return defaults;
            var intOf = (string name, int fallback) =>
            {
                if (!root.TryGetProperty(name, out var v)) return fallback;
                if (v.TryGetInt32(out var n)) return n;
                return v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;
            };
            var strOf = (string name, string fallback) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
            var boolOf = (string name, bool fallback) => root.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : fallback;
            return defaults with
            {
                StartNumber = intOf("startNumber", defaults.StartNumber),
                Separator = strOf("separator", defaults.Separator),
                PadDigits = intOf("padDigits", defaults.PadDigits),
                ShowFinYear = boolOf("showFinYear", defaults.ShowFinYear),
                Random = strOf("format", "branded") == "random",
                OfflineStart = intOf("offlineRangeStart", defaults.OfflineStart),
                OfflineEnd = intOf("offlineRangeEnd", defaults.OfflineEnd)
            };
        }
        catch (JsonException) { return defaults; }
    }

    private async Task<(long Next, NumberSettings Settings)> NextCounterAsync(string prefix, CancellationToken ct)
    {
        var setting = await _db.ApplicationSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == "invoiceNumberSettings", ct);
        var s = ReadNumberSettings(setting?.Value);

        var used = new HashSet<long>();
        void Collect(IEnumerable<string> numbers)
        {
            foreach (var number in numbers)
            {
                var m = Regex.Match(number ?? "", @"(\d+)\s*$");
                if (m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0)
                    used.Add(n);
            }
        }

        var invoices = await _db.Invoices.AsNoTracking().Select(i => new { i.InvoiceType, i.InvoiceNumber }).ToListAsync(ct);
        Collect(invoices.Where(i => InvoicePrefixByType.TryGetValue(i.InvoiceType, out var p) && p == prefix).Select(i => i.InvoiceNumber));
        if (prefix == "PO")
        {
            Collect(await _db.Purchases.AsNoTracking().Select(p => p.InvoiceNumber).ToListAsync(ct));
            Collect(await _db.SalesOrders.AsNoTracking().Select(o => o.OrderNumber).ToListAsync(ct));
        }
        if (prefix == "SO") Collect(await _db.SalesOrders.AsNoTracking().Select(o => o.OrderNumber).ToListAsync(ct));
        if (prefix == "RT") Collect(await _db.ReturnOrders.AsNoTracking().Select(r => r.ReturnNumber).ToListAsync(ct));
        if (prefix == "RCP") Collect(await _db.Receipts.AsNoTracking().Select(r => r.ReceiptNo).ToListAsync(ct));

        var maxUsed = used.Count == 0 ? 0 : used.Max();
        var limit = Math.Max(maxUsed + 1, 999999L);
        for (var i = (long)s.StartNumber; i <= limit; i++)
        {
            if (s.OfflineStart > 0 && s.OfflineEnd > 0 && i >= s.OfflineStart && i <= s.OfflineEnd) continue;
            if (!used.Contains(i)) return (i, s);
        }
        return (maxUsed + 1, s);
    }

    private static string FormatNumber(string prefix, long number, NumberSettings s)
    {
        var sep = s.Separator;
        if (s.Random)
        {
            const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var rand = new string(Enumerable.Range(0, 6).Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]).ToArray());
            return $"{prefix}{sep}{rand}";
        }
        var padded = number.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(s.PadDigits, 0), '0');
        if (!s.ShowFinYear) return $"{prefix}{sep}{padded}";
        var year = DateTime.UtcNow.Year;
        return $"{prefix}{sep}{year}-{(year + 1) % 100:00}{sep}{padded}";
    }
}

public record MetaSetRequest(string? Value);
