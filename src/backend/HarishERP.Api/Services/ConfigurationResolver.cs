using System.Text.Json;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HarishERP.Api.Services;

// Who is asking. Anything null is simply not part of the resolution chain.
public sealed record ConfigurationContext(
    string CountryCode,
    string? IndustryKey,
    string? CompanyId,
    string? BranchId,
    string? UserId);

public interface IConfigurationResolver
{
    Task<IReadOnlyDictionary<string, ConfigurationValueDto>> ResolveAsync(
        ConfigurationContext context, CancellationToken ct);
}

public sealed class ConfigurationResolver(AppDbContext db, IMemoryCache cache, ITenantContext tenants) : IConfigurationResolver
{
    // Single-process cache bust. The app is deployed as one instance per tenant database;
    // a multi-instance deployment needs a shared invalidation signal instead.
    private static int _storeVersion;

    public static void Invalidate() => Interlocked.Increment(ref _storeVersion);

    public async Task<IReadOnlyDictionary<string, ConfigurationValueDto>> ResolveAsync(
        ConfigurationContext context, CancellationToken ct)
    {
        var tenantKey = tenants.TenantKey;
        var cacheKey = string.Join('|', "cfg", tenantKey, context.CountryCode, context.IndustryKey,
            context.CompanyId, context.BranchId, context.UserId, Volatile.Read(ref _storeVersion));

        if (cache.TryGetValue<IReadOnlyDictionary<string, ConfigurationValueDto>>(cacheKey, out var cached) && cached is not null)
            return cached;

        // In shared-database mode the tenant query filter hides unowned platform rows, but
        // platform-scope configuration is global and must stay resolvable for every tenant.
        var entries = await db.ConfigurationEntries
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.IsActive && (
                e.TenantKey == tenantKey ||
                (!db.SharedTenantIsolation && e.TenantKey == null) ||
                (e.TenantKey == null && e.Scope == ConfigurationScopes.Platform)))
            .ToListAsync(ct);

        var scopeRefs = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [ConfigurationScopes.Platform] = null,
            [ConfigurationScopes.Country] = context.CountryCode,
            [ConfigurationScopes.Industry] = context.IndustryKey,
            [ConfigurationScopes.Tenant] = tenantKey,
            [ConfigurationScopes.Company] = context.CompanyId,
            [ConfigurationScopes.Branch] = context.BranchId,
            [ConfigurationScopes.User] = context.UserId
        };

        var rank = ConfigurationScopes.Order
            .Select((scope, index) => (scope, index))
            .ToDictionary(x => x.scope, x => x.index, StringComparer.OrdinalIgnoreCase);

        var winners = new Dictionary<string, (int Rank, ConfigurationEntry Entry)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (!scopeRefs.TryGetValue(entry.Scope, out var expectedRef)) continue;
            if (entry.Scope != ConfigurationScopes.Platform &&
                (string.IsNullOrWhiteSpace(expectedRef) ||
                 !string.Equals(entry.ScopeRef, expectedRef, StringComparison.OrdinalIgnoreCase)))
                continue;

            var entryRank = rank[entry.Scope];
            if (!winners.TryGetValue(entry.Key, out var current) || entryRank > current.Rank)
                winners[entry.Key] = (entryRank, entry);
        }

        var result = winners.ToDictionary(
            w => w.Key,
            w => new ConfigurationValueDto(w.Key, Parse(w.Value.Entry.ValueJson), w.Value.Entry.Scope),
            StringComparer.OrdinalIgnoreCase);

        cache.Set(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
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
