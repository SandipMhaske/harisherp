using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections;

namespace HarishERP.Tests;

public class TrashTenantIsolationTests
{
    [Fact]
    public async Task List_Restore_And_Purge_AreScopedToTenant()
    {
        var name = $"trash-tenant-{Guid.NewGuid():N}";
        Guid trashedA;
        Guid trashedB;

        await using (var seed = NewDb(name, "tenant-a"))
        {
            var invoice = TrashedInvoice("INV-A-1");
            seed.Invoices.Add(invoice);
            await seed.SaveChangesAsync();
            trashedA = invoice.Id;
        }
        await using (var seed = NewDb(name, "tenant-b"))
        {
            var invoice = TrashedInvoice("INV-B-1");
            seed.Invoices.Add(invoice);
            await seed.SaveChangesAsync();
            trashedB = invoice.Id;
        }

        await using (var dbA = NewDb(name, "tenant-a"))
        {
            var controller = new TrashController(dbA, new FixedTenantContext("tenant-a"));
            var value = Assert.IsType<OkObjectResult>(await controller.List(default)).Value!;
            var ids = ((IEnumerable)value).Cast<object>()
                .Select(x => (Guid)x.GetType().GetProperty("Id")!.GetValue(x)!)
                .ToList();

            Assert.Contains(trashedA, ids);
            Assert.DoesNotContain(trashedB, ids);

            Assert.IsType<NotFoundResult>(await controller.Restore(trashedB.ToString(), default));
            Assert.IsType<NotFoundResult>(await controller.Purge(trashedB.ToString(), default));
        }

        await using (var dbB = NewDb(name, "tenant-b"))
        {
            Assert.True((await dbB.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == trashedB)).IsTrashed);
        }
    }

    private static AppDbContext NewDb(string name, string tenant) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options,
        tenant: new FixedTenantContext(tenant));

    private static Invoice TrashedInvoice(string number) => new()
    {
        InvoiceNumber = number,
        InvoiceType = "tax-invoice",
        InvoiceDate = DateTime.UtcNow.Date,
        IsTrashed = true,
        TrashedAtUtc = DateTime.UtcNow
    };

    private sealed class FixedTenantContext(string tenant) : ITenantContext
    {
        public string? TenantKey => tenant;
        public string? BranchId => null;
    }
}
