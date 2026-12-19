using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public sealed class DeliveryIsolationTests
{
    private sealed class Tenant(string key) : ITenantContext { public string? TenantKey => key; public string? BranchId => null; }
    private static AppDbContext Db(DbContextOptions<AppDbContext> options, string tenant) => new(options, changes: null, tenant: new Tenant(tenant));
    private static DbContextOptions<AppDbContext> Opts() => new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"del-iso-{Guid.NewGuid()}").Options;

    [Fact]
    public async Task Deliveries_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "a")) { a.Deliveries.Add(new Delivery { InvoiceNumber = "INV-A", ClientName = "CA", Status = "assigned" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "b")) { b.Deliveries.Add(new Delivery { InvoiceNumber = "INV-B", ClientName = "CB", Status = "assigned" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "a")) { var row = await a.Deliveries.SingleAsync(); Assert.Equal("INV-A", row.InvoiceNumber); }
        using (var b = Db(o, "b")) { var row = await b.Deliveries.SingleAsync(); Assert.Equal("INV-B", row.InvoiceNumber); }
    }

    [Fact]
    public async Task DeliveryPersons_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "a")) { a.DeliveryPersons.Add(new DeliveryPerson { Name = "Driver A", Phone = "1" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "b")) { Assert.Empty(await b.DeliveryPersons.ToListAsync()); }
    }
}
