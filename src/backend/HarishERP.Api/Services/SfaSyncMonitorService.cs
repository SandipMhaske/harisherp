using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HarishERP.Api.Services;

/// <summary>Background monitor for SFA sync health (no MDM/push). Logs failed/stale mobile sync ops for operators.</summary>
public sealed class SfaSyncMonitorService(IServiceScopeFactory scopes, IConfiguration config, ILogger<SfaSyncMonitorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken); } catch (OperationCanceledException) { return; }
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await BackgroundTenants.ForEachTenantAsync(scopes, config, stoppingToken, async (services, key) =>
                {
                    var db = services.GetRequiredService<AppDbContext>();
                    var since = DateTime.UtcNow.AddHours(-24);
                    var failed = await db.MobileSyncOperations.CountAsync(x => x.Status == "failed" && x.CreatedAtUtc >= since, stoppingToken);
                    if (failed > 0) logger.LogWarning("SFA sync monitor: {Failed} failed mobile sync ops in last 24h for tenant {Tenant}.", failed, key ?? "(default)");
                }, (ex, _) => logger.LogWarning("SFA sync monitor tick failed ({ErrorType})", ex.GetType().Name));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("SFA sync monitor tick failed ({ErrorType})", ex.GetType().Name);
            }
            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) break; } catch (OperationCanceledException) { break; }
        }
    }
}
