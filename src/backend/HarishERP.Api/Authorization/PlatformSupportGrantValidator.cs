using System.Security.Claims;
using Microsoft.Data.SqlClient;

namespace HarishERP.Api.Authorization;

public interface IPlatformSupportGrantValidator
{
    Task<bool> HasSupportGrantAsync(ClaimsPrincipal user, string? tenantKey, string module, CancellationToken ct);
}

public sealed class PlatformSupportGrantValidator(IConfiguration configuration) : IPlatformSupportGrantValidator
{
    public async Task<bool> HasSupportGrantAsync(ClaimsPrincipal user, string? tenantKey, string module, CancellationToken ct)
    {
        // PlatformSupport needs a customer-authorised, unexpired, unrevoked, narrow-scope grant; never a tenant Owner/Admin or a blanket bypass.
        if (!user.IsInRole("PlatformSupport")) return false;
        if (user.IsInRole("Owner") || user.IsInRole("Admin") || user.IsInRole("PlatformAdmin")) return false; // no blanket; support token not tenant owner
        var connectionString = configuration.GetConnectionString("Platform");
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(tenantKey)) return false;

        var ids = user.FindAll(ClaimTypes.NameIdentifier).Select(c => c.Value)
            .Concat(user.FindAll("sub").Select(c => c.Value))
            .Concat(user.FindAll(ClaimTypes.Name).Select(c => c.Value))
            .Concat(user.FindAll(ClaimTypes.Email).Select(c => c.Value))
            .Concat(user.FindAll("name").Select(c => c.Value))
            .Concat(user.FindAll("email").Select(c => c.Value))
            .Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (ids.Count == 0) return false;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT g.[Scope]
            FROM [dbo].[SupportGrants] g
            JOIN [dbo].[Tenants] t ON t.[Id] = g.[TenantId]
            WHERE t.[Key] = @tenantKey
              AND g.[Revoked] = 0
              AND g.[ExpiresAtUtc] > @now
              AND (g.[GrantedTo] IN (SELECT value FROM STRING_SPLIT(@ids, ',')))
            """;
        command.Parameters.AddWithValue("@tenantKey", tenantKey);
        command.Parameters.AddWithValue("@now", DateTime.UtcNow);
        command.Parameters.AddWithValue("@ids", string.Join(',', ids.Select(i => i.Replace(",", ""))));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var scope = reader.IsDBNull(0) ? "" : reader.GetString(0);
            if (ScopeAllows(scope, module)) return true;
        }
        return false;
    }

    public static bool ScopeAllows(string scope, string module)
    {
        // Empty scope = no grant for tenant API. `*`/`all` explicit signed scope. module name or `module:<name>`.
        if (string.IsNullOrWhiteSpace(scope)) return false;
        var s = scope.Trim();
        if (s == "*" || s.Equals("all", StringComparison.OrdinalIgnoreCase)) return true;
        return s.Equals(module, StringComparison.OrdinalIgnoreCase)
            || s.Equals($"module:{module}", StringComparison.OrdinalIgnoreCase)
            || s.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(p => p == "*" || p.Equals(module, StringComparison.OrdinalIgnoreCase) || p.Equals($"module:{module}", StringComparison.OrdinalIgnoreCase));
    }
}
