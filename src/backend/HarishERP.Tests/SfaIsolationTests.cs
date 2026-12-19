using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public sealed class SfaIsolationTests
{
    private sealed class Tenant(string key) : ITenantContext { public string? TenantKey => key; public string? BranchId => null; }
    private static AppDbContext NewDb(DbContextOptions<AppDbContext> options, string tenant) => new(options, changes: null, tenant: new Tenant(tenant));

    [Fact]
    public async Task CustomerAssignments_AreTenantScoped()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"sfa-iso-{Guid.NewGuid()}").Options;
        var clientA = Guid.NewGuid(); var clientB = Guid.NewGuid(); var empA = Guid.NewGuid(); var empB = Guid.NewGuid();
        using (var a = NewDb(options, "a"))
        {
            a.Employees.Add(new Employee { Id = empA, Name = "A" });
            a.Clients.Add(new Client { Id = clientA, Name = "Client A" });
            var asg = new SalesmanAssignment { EmployeeId = empA, SalesmanCode = "A1" };
            a.SalesmanAssignments.Add(asg);
            a.SalesmanCustomerAssignments.Add(new SalesmanCustomerAssignment { SalesmanAssignmentId = asg.Id, ClientId = clientA });
            await a.SaveChangesAsync();
        }
        using (var b = NewDb(options, "b"))
        {
            b.Employees.Add(new Employee { Id = empB, Name = "B" });
            b.Clients.Add(new Client { Id = clientB, Name = "Client B" });
            await b.SaveChangesAsync();
        }
        using (var a = NewDb(options, "a"))
        {
            Assert.Single(await a.Clients.ToListAsync());
            Assert.Equal("Client A", (await a.Clients.SingleAsync()).Name);
            Assert.Single(await a.SalesmanAssignments.ToListAsync());
            Assert.Single(await a.SalesmanCustomerAssignments.ToListAsync());
            Assert.Empty(await a.SalesmanCustomerAssignments.Where(x => x.ClientId == clientB).ToListAsync());
        }
        using (var b = NewDb(options, "b"))
        {
            Assert.Single(await b.Clients.ToListAsync());
            Assert.Equal("Client B", (await b.Clients.SingleAsync()).Name);
            Assert.Empty(await b.SalesmanAssignments.ToListAsync());
            Assert.Empty(await b.SalesmanCustomerAssignments.ToListAsync());
        }
    }

    [Fact]
    public async Task MobileSyncOperation_IsTenantScoped_AndHasUniqueIndex()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"sfa-sync-{Guid.NewGuid()}").Options;
        using (var a = NewDb(options, "a"))
        {
            a.MobileSyncOperations.Add(new MobileSyncOperation { OperationId = "op-1", DeviceId = "dev", UserId = "u", EntityType = "lead", EntityId = "e1", OperationType = "create" });
            await a.SaveChangesAsync();
        }
        using (var b = NewDb(options, "b"))
        {
            // same operation id in a different tenant is allowed (tenant-scoped uniqueness)
            b.MobileSyncOperations.Add(new MobileSyncOperation { OperationId = "op-1", DeviceId = "dev", UserId = "u", EntityType = "lead", EntityId = "e1", OperationType = "create" });
            await b.SaveChangesAsync();
            Assert.Single(await b.MobileSyncOperations.ToListAsync());
        }
        using (var a = NewDb(options, "a"))
        {
            Assert.Single(await a.MobileSyncOperations.ToListAsync());
            var et = a.Model.FindEntityType(typeof(MobileSyncOperation))!;
            var index = et.GetIndexes().Single(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(MobileSyncOperation.TenantKey), nameof(MobileSyncOperation.OperationId) }));
            Assert.True(index.IsUnique);
        }
    }

    [Fact]
    public async Task Visits_Orders_Collections_AreTenantScoped()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"sfa-scope-{Guid.NewGuid()}").Options;
        Guid asgA, clientA;
        using (var a = NewDb(options, "a"))
        {
            var emp = new Employee { Name = "EA" }; a.Employees.Add(emp);
            var c = new Client { Name = "CA" }; a.Clients.Add(c);
            var asg = new SalesmanAssignment { EmployeeId = emp.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg);
            asgA = asg.Id; clientA = c.Id;
            a.CustomerVisits.Add(new CustomerVisit { SalesmanAssignmentId = asg.Id, ClientId = c.Id, PlannedAt = DateTime.UtcNow.Date });
            a.SalesOrders.Add(new SalesOrder { ClientId = c.Id, ClientNameSnapshot = c.Name, OrderNumber = "SO-A", Total = 10 });
            a.Receipts.Add(new Receipt { ClientName = c.Name, Amount = 5, ReceiptNo = "R-A" });
            await a.SaveChangesAsync();
        }
        using (var b = NewDb(options, "b"))
        {
            var emp = new Employee { Name = "EB" }; b.Employees.Add(emp);
            var c = new Client { Name = "CB" }; b.Clients.Add(c);
            var asg = new SalesmanAssignment { EmployeeId = emp.Id, SalesmanCode = "B1" }; b.SalesmanAssignments.Add(asg);
            b.CustomerVisits.Add(new CustomerVisit { SalesmanAssignmentId = asg.Id, ClientId = c.Id, PlannedAt = DateTime.UtcNow.Date });
            b.SalesOrders.Add(new SalesOrder { ClientId = c.Id, ClientNameSnapshot = c.Name, OrderNumber = "SO-B", Total = 20 });
            b.Receipts.Add(new Receipt { ClientName = c.Name, Amount = 7, ReceiptNo = "R-B" });
            await b.SaveChangesAsync();
        }
        using (var a = NewDb(options, "a"))
        {
            Assert.Single(await a.CustomerVisits.ToListAsync());
            Assert.Single(await a.SalesOrders.ToListAsync());
            Assert.Single(await a.Receipts.ToListAsync());
            Assert.Equal("SO-A", (await a.SalesOrders.SingleAsync()).OrderNumber);
            Assert.DoesNotContain(await a.SalesOrders.Select(x => x.OrderNumber).ToListAsync(), x => x == "SO-B");
        }
        using (var b = NewDb(options, "b"))
        {
            Assert.Equal("SO-B", (await b.SalesOrders.SingleAsync()).OrderNumber);
            Assert.Empty(await b.SalesmanAssignments.Where(x => x.Id == asgA).ToListAsync());
        }
    }
}
