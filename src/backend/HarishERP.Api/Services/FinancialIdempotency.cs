using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Api.Services;

public static class FinancialIdempotency
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string? ReadKey(HttpRequest request)
    {
        var key = request.Headers["Idempotency-Key"].ToString().Trim();
        return key.Length == 0 ? null : key;
    }

    public static string Hash(string? tenantKey, string? userId, string kind, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantKey ?? ""}\u001f{userId ?? ""}\u001f{kind}\u001f{key}")));

    public static async Task<TDto?> ReplayAsync<TDto>(AppDbContext db, string hash, CancellationToken ct) where TDto : class
    {
        var row = await db.FinancialCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == hash, ct);
        return row is null ? null : JsonSerializer.Deserialize<TDto>(row.ResultJson, JsonOptions);
    }

    public static void Remember(AppDbContext db, string hash, string kind, object dto) =>
        db.FinancialCommands.Add(new FinancialCommand
        {
            KeyHash = hash,
            Kind = kind,
            ResultJson = JsonSerializer.Serialize(dto, JsonOptions)
        });

    // Payroll controllers keep their original constructor contract, so tenancy comes from the request.
    public static Task<(string? Hash, TDto? Replay)> BeginAsync<TDto>(
        AppDbContext db, HttpRequest request, string kind, CancellationToken ct) where TDto : class =>
        BeginAsync<TDto>(db, request, request.HttpContext.RequestServices.GetRequiredService<ITenantContext>(), kind, ct);

    public static async Task<(string? Hash, TDto? Replay)> BeginAsync<TDto>(
        AppDbContext db, HttpRequest request, ITenantContext tenants, string kind, CancellationToken ct) where TDto : class
    {
        var key = ReadKey(request);
        if (key is null) return (null, null);
        var userId = request.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var hash = Hash(tenants.TenantKey, userId, kind, key);
        return (hash, await ReplayAsync<TDto>(db, hash, ct));
    }

    public static Task<ActionResult<TDto>> SaveReplayableAsync<TDto>(
        AppDbContext db, string hash, string kind, TDto dto,
        Func<TDto, ActionResult<TDto>> onSaved, CancellationToken ct) where TDto : class =>
        SaveAsync(db, hash, kind, dto, onSaved, ct);

    public static Task<IActionResult> SaveReplayableActionAsync<TDto>(
        AppDbContext db, string hash, string kind, TDto dto,
        Func<TDto, IActionResult> onSaved, CancellationToken ct) where TDto : class =>
        SaveAsync(db, hash, kind, dto, onSaved, ct);

    private static async Task<TResult> SaveAsync<TDto, TResult>(
        AppDbContext db, string hash, string kind, TDto dto,
        Func<TDto, TResult> onSaved, CancellationToken ct) where TDto : class
    {
        Remember(db, hash, kind, dto);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var saved = await ReplayAsync<TDto>(db, hash, ct);
            if (saved is not null) return onSaved(saved);
            throw;
        }
        return onSaved(dto);
    }
}
