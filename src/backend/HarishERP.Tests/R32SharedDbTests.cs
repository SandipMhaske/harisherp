using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public sealed class R32SharedDbTests
{
    private sealed class Tenant(string key) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
    }

    private static AppDbContext NewDb(DbContextOptions<AppDbContext> options, string tenant) =>
        new(options, changes: null, tenant: new Tenant(tenant));

    [Fact]
    public async Task SaveChanges_CannotSpoofTenantKey()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"r32-spoof-{Guid.NewGuid()}").Options;
        using var db = NewDb(options, "tenant-a");
        db.Clients.Add(new Client { Name = "A", TenantKey = "tenant-b" });
        await db.SaveChangesAsync();

        var saved = await db.Clients.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("tenant-a", saved.TenantKey);
    }
}
