using System.Data;
using HarishERP.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

/// <summary>
/// Removes audit-log rows past the retention window. Default 8 years matches the Companies Act
/// books/records window; set Compliance:AuditLogRetentionDays to 0 to keep rows forever.
/// </summary>
// Single-tenant hosts prune the default connection; SaaS hosts iterate tenants via BackgroundTenants.
public sealed class AuditRetentionService(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<AuditRetentionService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                var days = config.GetValue("Compliance:AuditLogRetentionDays", 2920);
                if (days > 0)
                {
                    await BackgroundTenants.ForEachTenantAsync(scopes, config, stoppingToken, async (services, key) =>
                    {
                        var db = services.GetRequiredService<AppDbContext>();
                        if (!db.Database.IsRelational()) return;

                        // The AuditLogs trigger blocks direct DELETE; the proc sets the session flag first.
                        var cutoff = DateTime.UtcNow.AddDays(-days);
                        var deleted = new SqlParameter("@Deleted", SqlDbType.Int) { Direction = ParameterDirection.Output };
                        await db.Database.ExecuteSqlRawAsync(
                            "EXEC sp_PruneAuditLogs @OlderThanUtc = {0}, @Deleted = @Deleted OUTPUT;",
                            [cutoff, deleted], stoppingToken);
                        if (deleted.Value is int removed && removed > 0)
                            log.LogInformation("Audit retention removed {Count} rows older than {Cutoff:o} for tenant {Tenant}", removed, cutoff, key ?? "(default)");
                    }, (ex, key) => log.LogWarning(ex, "Audit retention pass failed for tenant {Tenant}", key ?? "(default)"));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Audit retention pass failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
