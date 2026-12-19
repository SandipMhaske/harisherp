using HarishERP.Api.Hubs;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace HarishERP.Api.Services;

public sealed class SignalrEntityChangeSink : IEntityChangeSink
{
    private readonly IHubContext<ErpHub> _hub;
    public SignalrEntityChangeSink(IHubContext<ErpHub> hub) => _hub = hub;

    public async Task NotifyAsync(IReadOnlyList<EntityChange> changes, CancellationToken cancellationToken = default)
    {
        foreach (var change in changes)
        {
            try
            {
                // No cross-tenant delivery; branch fan-out only to matching server-derived branch_id; unbranched always receives.
                await _hub.Clients.Group(ErpHub.DeskGroup(change.TenantKey)).SendAsync("entityChanged", change, cancellationToken);
                if (!string.IsNullOrWhiteSpace(change.BranchId))
                    await _hub.Clients.Group(ErpHub.DeskGroup(change.TenantKey, change.BranchId)).SendAsync("entityChanged", change, cancellationToken);

                if (change.Entity == "Delivery")
                {
                    await _hub.Clients.Group(ErpHub.SalesmanGroup(change.TenantKey)).SendAsync("deliveryChanged", change, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(change.BranchId))
                        await _hub.Clients.Group(ErpHub.SalesmanGroup(change.TenantKey, change.BranchId)).SendAsync("deliveryChanged", change, cancellationToken);
                }
            }
            catch
            {
                // Live updates are best-effort; the database write has already committed.
            }
        }
    }
}
