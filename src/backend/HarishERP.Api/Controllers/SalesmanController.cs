using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
[RequireModule("salesman")]
public sealed class SalesmanController : ControllerBase
{
    private const string ConfigKey = "salesman_config";
    private const int MaxFailures = 5;
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(1);
    private static readonly ConcurrentDictionary<string, Attempt> FailedAttempts = new();
    private sealed record Attempt(int Count, DateTimeOffset? LockedUntil);

    private readonly AppDbContext _db;
    public SalesmanController(AppDbContext db) => _db = db;

    [HttpGet("salesman-config")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == ConfigKey, ct);
        var cfg = ReadConfig(s?.Value);
        var pinSet = !string.IsNullOrEmpty(Text(cfg, "pinHash"));
        cfg.Remove("pinHash");
        cfg.Remove("accessPin");
        cfg.Remove("pin");
        cfg.Remove("currentPin");
        cfg["lanEnabled"] = JsonSerializer.SerializeToElement(Flag(cfg, "lanEnabled"));
        cfg["pinSet"] = JsonSerializer.SerializeToElement(pinSet);
        cfg["hasPin"] = JsonSerializer.SerializeToElement(pinSet);
        cfg["businessName"] = JsonSerializer.SerializeToElement(Text(cfg, "businessName") ?? "");
        return Ok(cfg);
    }

    [HttpPost("salesman-config")]
    [Authorize(Roles = "Owner,Admin")]
    [RequirePermission("staff.edit")]
    public async Task<IActionResult> Save([FromBody] JsonElement body, CancellationToken ct)
    {
        if (body.ValueKind != JsonValueKind.Object) return BadRequest(new { error = "Invalid config", code = "bad-request" });
        var changes = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body.GetRawText()) ?? new();
        var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == ConfigKey, ct);
        var cfg = ReadConfig(s?.Value);

        var existingHash = Text(cfg, "pinHash") ?? "";
        if (!string.IsNullOrEmpty(existingHash))
        {
            var current = Text(changes, "currentPin");
            if (string.IsNullOrEmpty(current) || !string.Equals(Hash(current), existingHash, StringComparison.OrdinalIgnoreCase))
                return Unauthorized(new { error = "Current PIN is required and must match", code = "current-pin-required" });
        }

        if (changes.TryGetValue("pin", out var pinValue))
        {
            if (pinValue.ValueKind != JsonValueKind.String) return BadRequest(new { error = "PIN must be a 4-10 digit string", code = "invalid-pin" });
            var pin = pinValue.GetString() ?? "";
            if (pin.Length == 0) cfg["pinHash"] = JsonSerializer.SerializeToElement("");
            else if (pin.Length is >= 4 and <= 10 && pin.All(char.IsAsciiDigit)) cfg["pinHash"] = JsonSerializer.SerializeToElement(Hash(pin));
            else return BadRequest(new { error = "PIN must be 4-10 digits", code = "invalid-pin" });
        }
        // Legacy desk clients write pinHash directly; keep accepting it.
        else if (changes.TryGetValue("pinHash", out var legacyHash) && legacyHash.ValueKind == JsonValueKind.String)
            cfg["pinHash"] = legacyHash;

        if (changes.TryGetValue("lanEnabled", out var lan))
        {
            if (lan.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return BadRequest(new { error = "lanEnabled must be a boolean", code = "bad-request" });
            cfg["lanEnabled"] = lan;
        }
        if (changes.TryGetValue("businessName", out var name))
        {
            if (name.ValueKind != JsonValueKind.String) return BadRequest(new { error = "businessName must be a string", code = "bad-request" });
            cfg["businessName"] = name;
        }

        cfg.Remove("pin");
        cfg.Remove("currentPin");
        if (s is null) { s = new ApplicationSetting { Key = ConfigKey }; _db.ApplicationSettings.Add(s); }
        s.Value = JsonSerializer.Serialize(cfg);
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true });
    }

    [HttpPost("salesman-config/verify")]
    [AllowAnonymous]
    public async Task<IActionResult> Verify([FromBody] PinRequest req, CancellationToken ct)
    {
        var s = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == ConfigKey, ct);
        var cfg = ReadConfig(s?.Value);
        var hash = Text(cfg, "pinHash");
        if (string.IsNullOrEmpty(hash)) return Ok(new { valid = true });

        // shortcut: per-process IP limit only; use a shared store if the API is scaled out.
        var key = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (IsLocked(key, out var retryAfter))
        {
            Response.Headers.Append("Retry-After", retryAfter.ToString());
            return StatusCode(429, new { error = "Too many failed PIN attempts. Try again later.", code = "rate-limited", retryAfterMs = retryAfter * 1000 });
        }

        var valid = string.Equals(Hash(req?.Pin ?? ""), hash, StringComparison.OrdinalIgnoreCase);
        if (valid) FailedAttempts.TryRemove(key, out _);
        else RecordFailure(key);
        return Ok(new { valid });
    }

    [HttpGet("network-info")]
    [Authorize(Roles = "Owner,Admin")]
    public IActionResult NetworkInfo()
    {
        string? ip = null;
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect("8.8.8.8", 65530);
            ip = (socket.LocalEndPoint as IPEndPoint)?.Address.ToString();
        }
        catch { }
        return Ok(new { lanIp = ip, port = 5100 });
    }

    private static bool IsLocked(string key, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        if (!FailedAttempts.TryGetValue(key, out var attempt) || attempt.LockedUntil is not { } until) return false;
        var remaining = until - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero) { FailedAttempts.TryRemove(key, out _); return false; }
        retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
        return true;
    }

    private static void RecordFailure(string key)
    {
        var attempt = FailedAttempts.AddOrUpdate(key,
            _ => new Attempt(1, null),
            (_, a) => a with { Count = a.Count + 1 });
        if (attempt.Count >= MaxFailures)
            FailedAttempts[key] = attempt with { LockedUntil = DateTimeOffset.UtcNow.Add(Lockout) };
    }

    private static Dictionary<string, JsonElement> ReadConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    private static string? Text(Dictionary<string, JsonElement> cfg, string key) =>
        cfg.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Flag(Dictionary<string, JsonElement> cfg, string key) =>
        cfg.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.True;

    private static string Hash(string pin) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pin))).ToLowerInvariant();
}

public record PinRequest(string Pin);
