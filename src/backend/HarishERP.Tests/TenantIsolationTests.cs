using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class TenantIsolationTests
{
    [Fact]
    public async Task SaveChanges_IgnoresClientSuppliedTenantKey()
    {
        await using var db = NewDb($"tenant-save-{Guid.NewGuid():N}", "tenant-a");
        var client = new Client { Name = "A", TenantKey = "tenant-b" };
        db.Clients.Add(client);
        await db.SaveChangesAsync();

        Assert.Equal("tenant-a", (await db.Clients.IgnoreQueryFilters().SingleAsync()).TenantKey);

        client.TenantKey = "tenant-b";
        await db.SaveChangesAsync();
        Assert.Equal("tenant-a", (await db.Clients.IgnoreQueryFilters().SingleAsync()).TenantKey);
    }

    [Fact]
    public async Task SaveChanges_WithoutTenantContext_DropsClientSuppliedTenantKey()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"tenant-null-{Guid.NewGuid():N}").Options;
        await using var db = new AppDbContext(options);
        db.Clients.Add(new Client { Name = "A", TenantKey = "spoofed" });
        await db.SaveChangesAsync();
        Assert.Null((await db.Clients.IgnoreQueryFilters().SingleAsync()).TenantKey);
    }

    [Fact]
    public async Task Queries_OnlyReturnCurrentTenantRows()
    {
        var name = $"tenant-isolation-{Guid.NewGuid():N}";
        await using (var write = NewDb(name, "tenant-a"))
        {
            write.Clients.Add(new Client { Name = "A" });
            await write.SaveChangesAsync();
        }
        await using (var write = NewDb(name, "tenant-b"))
        {
            write.Clients.Add(new Client { Name = "B" });
            await write.SaveChangesAsync();
        }

        await using var tenantA = NewDb(name, "tenant-a");
        await using var tenantB = NewDb(name, "tenant-b");
        Assert.Equal("A", Assert.Single(await tenantA.Clients.ToListAsync()).Name);
        Assert.Equal("B", Assert.Single(await tenantB.Clients.ToListAsync()).Name);
    }

    private static AppDbContext NewDb(string name, string tenant) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options,
        tenant: new FixedTenantContext(tenant));

    private sealed class FixedTenantContext(string tenant) : ITenantContext
    {
        public string? TenantKey => tenant;
        public string? BranchId => null;
    }
}
