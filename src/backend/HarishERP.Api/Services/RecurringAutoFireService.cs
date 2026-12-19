using HarishERP.Api.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HarishERP.Api.Services;

/// <summary>
/// Auto-fire due recurring invoice templates. The cron lives here; generation logic
/// stays in <see cref="RecurringController"/> so manual and scheduled runs behave identically.
/// </summary>
// Single-tenant hosts use the default connection; SaaS hosts iterate tenants via BackgroundTenants.
public sealed class RecurringAutoFireService(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<RecurringAutoFireService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let startup/migrations settle; then poll. Templates are date-based, so 15 minutes is plenty.
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            try
            {
                await BackgroundTenants.ForEachTenantAsync(scopes, config, stoppingToken, async (services, key) =>
                {
                    var recurring = services.GetRequiredService<RecurringController>();
                    var generated = await recurring.GenerateDueAsync(stoppingToken);
                    if (generated > 0) log.LogInformation("Recurring auto-fire generated {Count} invoice(s) for tenant {Tenant}", generated, key ?? "(default)");
                }, (ex, key) => log.LogWarning(ex, "Recurring auto-fire pass failed for tenant {Tenant}", key ?? "(default)"));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Recurring auto-fire pass failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
