using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Linq.Expressions;

namespace HarishERP.Infrastructure.Tenancy;

public interface ITenantContext
{
    string? TenantKey { get; }
    string? BranchId { get; }
    // Shared-DB deployments hide legacy unowned rows; single-tenant installs keep them visible.
    bool SharedDatabase => false;
}

public sealed class TenantContext(IHttpContextAccessor accessor, IConfiguration configuration) : ITenantContext
{
    private static readonly AsyncLocal<string?> AmbientTenant = new();

    // Background jobs in SaaS mode iterate tenants without an HttpContext.
    public static IDisposable UseTenant(string? tenantKey)
    {
        var previous = AmbientTenant.Value;
        AmbientTenant.Value = string.IsNullOrWhiteSpace(tenantKey) ? null : tenantKey;
        return new RestoreTenant(previous);
    }

    private sealed class RestoreTenant(string? previous) : IDisposable
    {
        public void Dispose() => AmbientTenant.Value = previous;
    }

    public string? TenantKey
    {
        get
        {
            var configured = configuration["Tenancy:Key"];
            var ambient = AmbientTenant.Value;
            if (!string.IsNullOrWhiteSpace(ambient))
            {
                if (!string.IsNullOrWhiteSpace(configured) && !string.Equals(ambient, configured, StringComparison.Ordinal))
                    throw new InvalidOperationException("Tenant claim does not match this deployment.");
                return ambient;
            }
            var claim = accessor.HttpContext?.User?.FindFirst("tenant_id")?.Value;
            if (string.IsNullOrWhiteSpace(claim)) return string.IsNullOrWhiteSpace(configured) ? null : configured;
            if (!string.IsNullOrWhiteSpace(configured) && !string.Equals(claim, configured, StringComparison.Ordinal))
                throw new InvalidOperationException("Tenant claim does not match this deployment.");
            return claim;
        }
    }

    public string? BranchId => accessor.HttpContext?.User?.FindFirst("branch_id")?.Value;

    public bool SharedDatabase => bool.TryParse(configuration["Tenancy:SharedDatabase"], out var shared) && shared;

    public string ConnectionString
    {
        get
        {
            var key = TenantKey;
            if (string.IsNullOrWhiteSpace(key)) return RequireDefault();
            // Shared-database opt-in: one SQL database, tenant isolation by TenantKey. Default remains per-tenant database.
            if (bool.TryParse(configuration["Tenancy:SharedDatabase"], out var shared) && shared)
                return RequireDefault();
            var mapped = configuration.GetConnectionString($"TenantDatabases:{key}");
            if (!string.IsNullOrWhiteSpace(mapped)) return mapped;
            // SaaS: one app serves many tenants, each with its own database. Same naming rule as the platform provisioner.
            var template = configuration["Tenancy:DatabaseTemplate"];
            if (!string.IsNullOrWhiteSpace(template))
                return template.Replace("{database}", $"HarishERP_{key.Replace("-", "_")}", StringComparison.OrdinalIgnoreCase);
            throw new InvalidOperationException($"No connection string configured for tenant '{key}'.");
        }
    }

    private string RequireDefault() =>
        configuration.GetConnectionString("Default") is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException("ConnectionStrings:Default must be configured (ConnectionStrings__Default).");
}
