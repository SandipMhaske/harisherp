using System.Text.Json;
using HarishERP.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace HarishERP.Api.Authorization;

public interface ILiveEntitlementService
{
    Task<bool> IsModuleEnabledAsync(string? tenantKey, string module, CancellationToken ct);
}

public sealed class LiveEntitlementService(IConfiguration configuration, IMemoryCache cache) : ILiveEntitlementService
{
    public static bool Evaluate(string[] modules, SubscriptionStatus? subscriptionStatus, string module) =>
        modules.Contains(module, StringComparer.OrdinalIgnoreCase)
        && subscriptionStatus is { } status
        && status is not (SubscriptionStatus.Cancelled or SubscriptionStatus.Suspended or SubscriptionStatus.Expired);

    public static string CacheKey(string tenantKey, string module) =>
        $"module-enabled:{tenantKey.ToLowerInvariant()}:{module.ToLowerInvariant()}";

    public async Task<bool> IsModuleEnabledAsync(string? tenantKey, string module, CancellationToken ct)
    {
        // On-prem instances have no platform record; keep them working while module claims are unset.
        if (string.IsNullOrWhiteSpace(configuration["Tenancy:EnabledModules"])) return true;
        if (string.IsNullOrWhiteSpace(tenantKey)) return false;

        var key = CacheKey(tenantKey, module);
        if (cache.TryGetValue<bool>(key, out var cached)) return cached;

        var enabled = await QueryPlatformAsync(tenantKey, module, ct);
        // Short TTL bounds stale access after a plan change while avoiding a platform query per request.
        cache.Set(key, enabled, TimeSpan.FromSeconds(30));
        return enabled;
    }

    private async Task<bool> QueryPlatformAsync(string tenantKey, string module, CancellationToken ct)
    {
        var connectionString = configuration.GetConnectionString("Platform");
        if (string.IsNullOrWhiteSpace(connectionString)) return false;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP 1 c.[EnabledModulesJson], s.[Status]
            FROM [dbo].[Tenants] t
            JOIN [dbo].[TenantConfigurations] c ON c.[TenantId] = t.[Id]
            LEFT JOIN [dbo].[Subscriptions] s ON s.[TenantId] = t.[Id]
            WHERE t.[Key] = @key
            """;
        command.Parameters.AddWithValue("@key", tenantKey);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return false;
        var modules = JsonSerializer.Deserialize<string[]>(reader.GetString(0)) ?? [];
        SubscriptionStatus? subscriptionStatus = reader.IsDBNull(1) ? null : (SubscriptionStatus)reader.GetInt32(1);
        return Evaluate(modules, subscriptionStatus, module);
    }
}
