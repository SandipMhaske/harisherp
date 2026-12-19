using HarishERP.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;

namespace HarishERP.Api.Services;

// Resolves which tenant databases a background tick should touch.
// Single-tenant / configured-host mode returns one null slot (the host's own connection).
public static class BackgroundTenants
{
    public static async Task<IReadOnlyList<string?>> ResolveAsync(IConfiguration config, CancellationToken ct)
    {
        var saas = !string.IsNullOrWhiteSpace(config["Tenancy:DatabaseTemplate"])
                   && string.IsNullOrWhiteSpace(config["Tenancy:Key"]);
        if (!saas) return [null];

        var platformCs = config.GetConnectionString("Platform");
        if (string.IsNullOrWhiteSpace(platformCs)) return [];

        var keys = new List<string?>();
        await using var connection = new SqlConnection(platformCs);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT [Key] FROM [dbo].[Tenants] ORDER BY [Key]";
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(0) && !string.IsNullOrWhiteSpace(reader.GetString(0)))
                keys.Add(reader.GetString(0));
        }
        return keys;
    }

    public static async Task ForEachTenantAsync(
        IServiceScopeFactory scopes,
        IConfiguration config,
        CancellationToken ct,
        Func<IServiceProvider, string?, Task> action,
        Action<Exception, string?>? onError = null)
    {
        foreach (var key in await ResolveAsync(config, ct))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var _ = TenantContext.UseTenant(key);
                using var scope = scopes.CreateScope();
                await action(scope.ServiceProvider, key);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && onError is not null)
            {
                onError(ex, key);
            }
        }
    }
}
