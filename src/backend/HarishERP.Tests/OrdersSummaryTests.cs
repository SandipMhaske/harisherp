using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public sealed class OrdersSummaryTests
{
    private sealed class Tenant(string key) : ITenantContext { public string? TenantKey => key; public string? BranchId => null; }
    private static AppDbContext Db(DbContextOptions<AppDbContext> options, string tenant) => new(options, changes: null, tenant: new Tenant(tenant));
    private static DbContextOptions<AppDbContext> Opts() => new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"orders-sum-{Guid.NewGuid()}").Options;

    [Fact]
    public async Task Summary_CountsOnlyCurrentTenant()
    {
        var o = Opts();
        using (var a = Db(o, "a"))
        {
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "A1", Status = "open", Total = 100m });
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "A2", Status = "converted", Total = 50m });
            await a.SaveChangesAsync();
        }
        using (var b = Db(o, "b"))
        {
            b.SalesOrders.Add(new SalesOrder { OrderNumber = "B1", Status = "open", Total = 900m });
            await b.SaveChangesAsync();
        }

        using var a2 = Db(o, "a");
        var result = await new OrdersController(a2, null!).Summary(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        using var doc = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(ok.Value));
        var root = doc.RootElement;
        Assert.Equal(2, root.GetProperty("total").GetInt32());
        Assert.Equal(1, root.GetProperty("open").GetInt32());
        Assert.Equal(1, root.GetProperty("converted").GetInt32());
        Assert.Equal(0, root.GetProperty("cancelled").GetInt32());
        Assert.Equal(100m, root.GetProperty("pendingValue").GetDecimal());
    }
}
