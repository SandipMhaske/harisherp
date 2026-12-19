namespace HarishERP.Api.Services;

/// <summary>
/// Wakes once a minute and lets NotificationService decide whether a daily
/// window is due. The stored dedupe key prevents a second send on restart.
/// </summary>
public sealed class NotificationScheduler(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<NotificationScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let startup finish (and tests run) before the first rule evaluation.
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await BackgroundTenants.ForEachTenantAsync(scopes, config, stoppingToken, async (services, _) =>
                {
                    var notifications = services.GetRequiredService<NotificationService>();
                    await notifications.TickAsync(stoppingToken);
                }, (ex, _) =>
                {
                    // Notification failures must not take the API down; log the type only.
                    logger.LogWarning("Notification scheduler tick failed ({ErrorType})", ex.GetType().Name);
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Notification scheduler tick failed ({ErrorType})", ex.GetType().Name);
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
