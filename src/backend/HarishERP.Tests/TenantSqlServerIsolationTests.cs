using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;

namespace HarishERP.Tests;

public sealed class TenantSqlServerIsolationTests
{
    [Fact]
    public async Task Tenant_filters_and_trash_ignorequeryfilters_are_scoped_on_real_sql_server()
    {
        var dbName = $"HarishERP_TenantIso_{Guid.NewGuid():N}";
        var cs = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options;
        try
        {
            await using (var setup = new AppDbContext(options, tenant: new FixedTenant("tenant-a")))
            {
                await setup.Database.MigrateAsync();
                setup.Clients.Add(new Client { Name = "A-only" });
                setup.Invoices.Add(TrashedInvoice("INV-A-1"));
                await setup.SaveChangesAsync();
            }
            await using (var setupB = new AppDbContext(options, tenant: new FixedTenant("tenant-b")))
            {
                setupB.Clients.Add(new Client { Name = "B-only" });
                setupB.Invoices.Add(TrashedInvoice("INV-B-1"));
                await setupB.SaveChangesAsync();
            }

            Guid trashedB;
            await using (var readA = new AppDbContext(options, tenant: new FixedTenant("tenant-a")))
            {
                var names = await readA.Clients.Select(c => c.Name).ToListAsync();
                Assert.Contains("A-only", names);
                Assert.DoesNotContain("B-only", names);
            }
            await using (var readB = new AppDbContext(options, tenant: new FixedTenant("tenant-b")))
            {
                trashedB = await readB.Invoices.IgnoreQueryFilters().Where(i => i.InvoiceNumber == "INV-B-1").Select(i => i.Id).SingleAsync();
            }

            await using (var dbA = new AppDbContext(options, tenant: new FixedTenant("tenant-a")))
            {
                var controller = new TrashController(dbA, new FixedTenant("tenant-a"));
                var value = Assert.IsType<OkObjectResult>(await controller.List(default)).Value!;
                var ids = ((System.Collections.IEnumerable)value).Cast<object>()
                    .Select(x => (Guid)x.GetType().GetProperty("Id")!.GetValue(x)!).ToList();
                Assert.DoesNotContain(trashedB, ids);
                Assert.IsType<NotFoundResult>(await controller.Restore(trashedB.ToString(), default));
                Assert.IsType<NotFoundResult>(await controller.Purge(trashedB.ToString(), default));
            }

            await using (var verifyB = new AppDbContext(options, tenant: new FixedTenant("tenant-b")))
            {
                Assert.True((await verifyB.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == trashedB)).IsTrashed);
            }
        }
        finally
        {
            await using var cleanup = new AppDbContext(options, tenant: new FixedTenant("tenant-a"));
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void TenantContext_claim_mismatch_is_rejected()
    {
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant_id", "tenant-b")], "test"));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Tenancy:Key", "tenant-a")])
            .Build();
        var ctx = new TenantContext(new HttpContextAccessor { HttpContext = http }, config);
        Assert.Throws<InvalidOperationException>(() => _ = ctx.TenantKey);
    }

    private static Invoice TrashedInvoice(string number) => new()
    {
        InvoiceNumber = number,
        InvoiceType = "tax-invoice",
        InvoiceDate = DateTime.UtcNow.Date,
        IsTrashed = true,
        TrashedAtUtc = DateTime.UtcNow
    };

    private sealed class FixedTenant(string tenant) : ITenantContext
    {
        public string? TenantKey => tenant;
        public string? BranchId => null;
    }
}
