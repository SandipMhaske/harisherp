using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HarishERP.Api.Hubs;

[Authorize]
public sealed class ErpHub(ITenantContext tenants) : Hub
{
    // Branch comes from the server-issued branch_id; clients cannot choose a branch.
    public static string DeskGroup(string? tenantKey, string? branchKey = null)
    {
        var t = tenantKey is null ? "desk" : $"desk:{tenantKey}";
        return string.IsNullOrWhiteSpace(branchKey) ? t : $"{t}:branch:{branchKey}";
    }

    public static string SalesmanGroup(string? tenantKey, string? branchKey = null)
    {
        var t = tenantKey is null ? "salesman" : $"salesman:{tenantKey}";
        return string.IsNullOrWhiteSpace(branchKey) ? t : $"{t}:branch:{branchKey}";
    }

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.Identity?.IsAuthenticated == true)
        {
            var key = tenants.TenantKey;
            var branch = Context.User.FindFirst("branch_id")?.Value; // server-issued; no client `branch_id` group choice
            await Groups.AddToGroupAsync(Context.ConnectionId, DeskGroup(key));
            await Groups.AddToGroupAsync(Context.ConnectionId, SalesmanGroup(key));
            await Groups.AddToGroupAsync(Context.ConnectionId, DeskGroup(key, branch));
            await Groups.AddToGroupAsync(Context.ConnectionId, SalesmanGroup(key, branch));
        }
        await base.OnConnectedAsync();
    }

    // Clients still call these; groups are derived server-side so a client cannot choose tenant/branch.
    public Task JoinDesk() => Task.CompletedTask;
    public Task JoinSalesman() => Task.CompletedTask;
}
