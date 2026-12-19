using HarishERP.Api.Controllers;
using HarishERP.Application.Common;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

/// <summary>Customer 360 reads per-customer rows from the server, not by filtering a page client-side.</summary>
public sealed class ClientFilterTests
{
    private sealed class Tenant(string key) : ITenantContext { public string? TenantKey => key; public string? BranchId => null; }
    private static AppDbContext Db(DbContextOptions<AppDbContext> options, string tenant) => new(options, changes: null, tenant: new Tenant(tenant));
    private static DbContextOptions<AppDbContext> Opts() => new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"client-filter-{Guid.NewGuid()}").Options;

    [Fact]
    public async Task InvoiceList_ByClientId_ScopesToTenantAndCustomer()
    {
        var o = Opts();
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        using (var a = Db(o, "a"))
        {
            a.Invoices.Add(new Invoice { InvoiceNumber = "A1", ClientId = mine, ClientNameSnapshot = "One", Total = 10m, InvoiceDate = new DateTime(2026, 1, 1) });
            a.Invoices.Add(new Invoice { InvoiceNumber = "A2", ClientId = other, ClientNameSnapshot = "Two", Total = 20m, InvoiceDate = new DateTime(2026, 1, 2) });
            await a.SaveChangesAsync();
        }
        using (var b = Db(o, "b"))
        {
            b.Invoices.Add(new Invoice { InvoiceNumber = "B1", ClientId = mine, ClientNameSnapshot = "One", Total = 99m, InvoiceDate = new DateTime(2026, 1, 3) });
            await b.SaveChangesAsync();
        }

        using var a2 = Db(o, "a");
        var result = await new InvoicesController(a2, null!, new Tenant("a")).List(clientId: mine, ct: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResult<HarishERP.Application.DTOs.InvoiceDto>>(ok.Value);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal("A1", page.Items[0].InvoiceNumber);
    }

    [Fact]
    public async Task OrderList_ByClientId_ScopesToCustomer()
    {
        var o = Opts();
        var mine = Guid.NewGuid();
        using (var a = Db(o, "a"))
        {
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "A1", ClientId = mine, Total = 10m });
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "A2", ClientId = Guid.NewGuid(), Total = 20m });
            await a.SaveChangesAsync();
        }

        using var a2 = Db(o, "a");
        var result = await new OrdersController(a2, null!).List(clientId: mine, ct: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResult<HarishERP.Application.DTOs.SalesOrderDto>>(ok.Value);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal("A1", page.Items[0].OrderNumber);
    }

    [Fact]
    public async Task OrderList_ByStatusAndSearch_FiltersServerSide()
    {
        var o = Opts();
        using (var a = Db(o, "a"))
        {
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "ORD-ALPHA", ClientNameSnapshot = "Kumar Stores", Status = "open", Total = 10m });
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "ORD-BETA", ClientNameSnapshot = "Kumar Stores", Status = "confirmed", Total = 20m });
            a.SalesOrders.Add(new SalesOrder { OrderNumber = "ORD-GAMMA", ClientNameSnapshot = "Other", Status = "confirmed", Total = 30m });
            await a.SaveChangesAsync();
        }
        using (var b = Db(o, "b"))
        {
            b.SalesOrders.Add(new SalesOrder { OrderNumber = "ORD-KUMAR", ClientNameSnapshot = "Kumar Stores", Status = "confirmed", Total = 99m });
            await b.SaveChangesAsync();
        }

        using var a2 = Db(o, "a");
        var result = await new OrdersController(a2, null!).List(status: "confirmed", q: "Kumar", ct: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var page = Assert.IsType<PagedResult<HarishERP.Application.DTOs.SalesOrderDto>>(ok.Value);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal("ORD-BETA", page.Items[0].OrderNumber);
    }
}
