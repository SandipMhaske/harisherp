using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public sealed class SfaTwoTenantIntegrationTests
{
    private sealed class Tenant(string key) : ITenantContext { public string? TenantKey => key; public string? BranchId => null; }
    private static AppDbContext Db(DbContextOptions<AppDbContext> options, string tenant) => new(options, changes: null, tenant: new Tenant(tenant));

    private static DbContextOptions<AppDbContext> Opts() => new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"sfa-2t-{Guid.NewGuid()}").Options;

    [Fact]
    public async Task T01_Assignments_AreTenantScoped()
    {
        var o = Opts();
        Guid empA;
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; a.Employees.Add(e); await a.SaveChangesAsync(); empA = e.Id; a.SalesmanAssignments.Add(new SalesmanAssignment { EmployeeId = empA, SalesmanCode = "A1" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { var e = new Employee { Name = "B" }; b.Employees.Add(e); b.SalesmanAssignments.Add(new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "B1" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var rows = await a.SalesmanAssignments.ToListAsync(); Assert.Single(rows); Assert.Equal(empA, rows[0].EmployeeId); }
        using (var b = Db(o, "other")) { Assert.Single(await b.SalesmanAssignments.ToListAsync()); }
    }

    [Fact]
    public async Task T02_CustomerAssignments_DoNotLeakAcrossTenants()
    {
        var o = Opts();
        Guid clientA;
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; var c = new Client { Name = "CA" }; a.AddRange(e, c); await a.SaveChangesAsync(); clientA = c.Id; var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg); await a.SaveChangesAsync(); a.SalesmanCustomerAssignments.Add(new SalesmanCustomerAssignment { SalesmanAssignmentId = asg.Id, ClientId = c.Id, Active = true }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesmanCustomerAssignments.ToListAsync()); Assert.Empty(await b.Clients.Where(x => x.Id == clientA).ToListAsync()); }
    }

    [Fact]
    public async Task T03_Visits_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; var c = new Client { Name = "CA" }; a.AddRange(e, c); await a.SaveChangesAsync(); var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg); await a.SaveChangesAsync(); a.CustomerVisits.Add(new CustomerVisit { SalesmanAssignmentId = asg.Id, ClientId = c.Id, PlannedAt = DateTime.UtcNow.Date, Status = "planned" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { var e = new Employee { Name = "B" }; var c = new Client { Name = "CB" }; b.AddRange(e, c); await b.SaveChangesAsync(); var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "B1" }; b.SalesmanAssignments.Add(asg); await b.SaveChangesAsync(); b.CustomerVisits.Add(new CustomerVisit { SalesmanAssignmentId = asg.Id, ClientId = c.Id, PlannedAt = DateTime.UtcNow.Date, Status = "planned" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { Assert.Single(await a.CustomerVisits.ToListAsync()); }
        using (var b = Db(o, "other")) { Assert.Single(await b.CustomerVisits.ToListAsync()); }
    }

    [Fact]
    public async Task T04_Orders_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var c = new Client { Name = "CA" }; a.Clients.Add(c); await a.SaveChangesAsync(); a.SalesOrders.Add(new SalesOrder { ClientId = c.Id, ClientNameSnapshot = c.Name, OrderNumber = "SO-A", Total = 100, Status = "open" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { var c = new Client { Name = "CB" }; b.Clients.Add(c); await b.SaveChangesAsync(); b.SalesOrders.Add(new SalesOrder { ClientId = c.Id, ClientNameSnapshot = c.Name, OrderNumber = "SO-B", Total = 200, Status = "open" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var rows = await a.SalesOrders.ToListAsync(); Assert.Single(rows); Assert.Equal("SO-A", rows[0].OrderNumber); }
    }

    [Fact]
    public async Task T05_Collections_Receipts_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.Receipts.Add(new Receipt { ClientName = "CA", Amount = 50, ReceiptNo = "R-A", Source = "sfa" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { b.Receipts.Add(new Receipt { ClientName = "CB", Amount = 70, ReceiptNo = "R-B", Source = "sfa" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var r = await a.Receipts.SingleAsync(); Assert.Equal("R-A", r.ReceiptNo); }
    }

    [Fact]
    public async Task T06_SyncOperations_AreTenantScoped_AndIdempotentKeyIsTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.MobileSyncOperations.Add(new MobileSyncOperation { OperationId = "op-1", DeviceId = "d1", UserId = "u1", EntityType = "visit-check-in", EntityId = "v1", OperationType = "update", Status = "applied" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { b.MobileSyncOperations.Add(new MobileSyncOperation { OperationId = "op-1", DeviceId = "d2", UserId = "u2", EntityType = "visit-check-in", EntityId = "v2", OperationType = "update", Status = "applied" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { Assert.Single(await a.MobileSyncOperations.ToListAsync()); }
        using (var b = Db(o, "other")) { Assert.Single(await b.MobileSyncOperations.ToListAsync()); }
    }

    [Fact]
    public async Task T07_AttendancePunch_AreTenantScoped()
    {
        var o = Opts();
        Guid asgA;
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; a.Employees.Add(e); await a.SaveChangesAsync(); var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg); await a.SaveChangesAsync(); asgA = asg.Id; a.SalesmanAttendancePunches.Add(new SalesmanAttendancePunch { SalesmanAssignmentId = asg.Id, Day = DateTime.UtcNow.Date, StartAt = DateTime.UtcNow }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesmanAttendancePunches.ToListAsync()); }
        using (var a = Db(o, "acme")) { Assert.Single(await a.SalesmanAttendancePunches.Where(x => x.SalesmanAssignmentId == asgA).ToListAsync()); }
    }

    [Fact]
    public async Task T08_Issues_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; var c = new Client { Name = "CA" }; a.AddRange(e, c); await a.SaveChangesAsync(); var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg); await a.SaveChangesAsync(); a.SalesIssues.Add(new SalesIssue { SalesmanAssignmentId = asg.Id, ClientId = c.Id, Subject = "Broken", Type = "complaint" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesIssues.ToListAsync()); }
    }

    [Fact]
    public async Task T09_Targets_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var e = new Employee { Name = "A" }; a.Employees.Add(e); await a.SaveChangesAsync(); var asg = new SalesmanAssignment { EmployeeId = e.Id, SalesmanCode = "A1" }; a.SalesmanAssignments.Add(asg); await a.SaveChangesAsync(); a.SalesTargets.Add(new SalesTarget { SalesmanAssignmentId = asg.Id, PeriodType = "monthly", PeriodStart = DateTime.UtcNow.Date, PeriodEnd = DateTime.UtcNow.Date.AddDays(30), SalesTargetAmount = 1000 }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesTargets.ToListAsync()); }
    }

    [Fact]
    public async Task T10_Leads_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.SalesLeads.Add(new SalesLead { BusinessName = "Lead A", Status = "new" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesLeads.ToListAsync()); b.SalesLeads.Add(new SalesLead { BusinessName = "Lead B", Status = "new" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { Assert.Equal("Lead A", (await a.SalesLeads.SingleAsync()).BusinessName); }
    }

    [Fact]
    public async Task T11_Devices_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.SalesmanDevices.Add(new SalesmanDevice { UserId = "u1", DeviceId = "dev-1", DeviceName = "A" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesmanDevices.ToListAsync()); }
    }

    [Fact]
    public async Task T12_SfaConfig_IsTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.TenantSfaConfigurations.Add(new TenantSfaConfiguration { VisitRadiusMeters = 150, GpsCheckInRequired = true, OrderWorkflow = "approval" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { b.TenantSfaConfigurations.Add(new TenantSfaConfiguration { VisitRadiusMeters = 50, GpsCheckInRequired = false, OrderWorkflow = "direct" }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var c = await a.TenantSfaConfigurations.SingleAsync(); Assert.Equal(150, c.VisitRadiusMeters); Assert.Equal("approval", c.OrderWorkflow); }
        using (var b = Db(o, "other")) { var c = await b.TenantSfaConfigurations.SingleAsync(); Assert.Equal(50, c.VisitRadiusMeters); }
    }

    [Fact]
    public async Task T13_Returns_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var c = new Client { Name = "CA" }; a.Clients.Add(c); await a.SaveChangesAsync(); a.ReturnOrders.Add(new ReturnOrder { ClientId = c.Id, ClientNameSnapshot = c.Name, ReturnNumber = "RET-A", Total = 10 }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.ReturnOrders.ToListAsync()); }
    }

    [Fact]
    public async Task T14_Routes_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var c = new Client { Name = "CA" }; a.Clients.Add(c); await a.SaveChangesAsync(); var r = new SalesRoute { Name = "Route A", Code = "RA" }; r.Stops.Add(new SalesRouteStop { ClientId = c.Id, Sequence = 1 }); a.SalesRoutes.Add(r); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesRoutes.ToListAsync()); }
        using (var a = Db(o, "acme")) { Assert.Single(await a.SalesRouteStops.ToListAsync()); }
    }

    [Fact]
    public async Task T15_Territories_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.SalesTerritories.Add(new SalesTerritory { Name = "North", Code = "N" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.SalesTerritories.ToListAsync()); }
    }

    [Fact]
    public async Task T16_ClientGeo_CreditLimit_AreTenantScoped()
    {
        var o = Opts();
        Guid idA;
        using (var a = Db(o, "acme")) { var c = new Client { Name = "CA", City = "AHILYANAGAR", Latitude = 19.0948, Longitude = 74.7480, CreditLimit = 5000 }; a.Clients.Add(c); await a.SaveChangesAsync(); idA = c.Id; }
        using (var b = Db(o, "other")) { Assert.Empty(await b.Clients.Where(x => x.Id == idA).ToListAsync()); b.Clients.Add(new Client { Name = "CB", City = "PUNE", Latitude = 18.5, Longitude = 73.8, CreditLimit = 999 }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var c = await a.Clients.SingleAsync(); Assert.Equal(5000, c.CreditLimit); Assert.Equal(19.0948, c.Latitude); }
    }

    [Fact]
    public async Task T17_Expenses_WithSfaMarker_AreTenantScoped()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { a.Expenses.Add(new Expense { Date = DateTime.UtcNow.Date, Description = "Fuel", Category = "Field", Amount = 100, PaymentMode = "Cash", Note = "[sfa:asg-a] fuel" }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { Assert.Empty(await b.Expenses.ToListAsync()); }
    }

    [Fact]
    public async Task T18_Outstanding_Invoices_AreTenantScoped_ForSfaCollections()
    {
        var o = Opts();
        using (var a = Db(o, "acme")) { var c = new Client { Name = "CA" }; a.Clients.Add(c); await a.SaveChangesAsync(); a.Invoices.Add(new Invoice { ClientId = c.Id, ClientNameSnapshot = c.Name, InvoiceNumber = "INV-A", Total = 100, PaidAmount = 20, PaymentStatus = "partial", InvoiceDate = DateTime.UtcNow.Date }); await a.SaveChangesAsync(); }
        using (var b = Db(o, "other")) { var c = new Client { Name = "CB" }; b.Clients.Add(c); await b.SaveChangesAsync(); b.Invoices.Add(new Invoice { ClientId = c.Id, ClientNameSnapshot = c.Name, InvoiceNumber = "INV-B", Total = 200, PaidAmount = 0, PaymentStatus = "unpaid", InvoiceDate = DateTime.UtcNow.Date }); await b.SaveChangesAsync(); }
        using (var a = Db(o, "acme")) { var inv = await a.Invoices.SingleAsync(); Assert.Equal("INV-A", inv.InvoiceNumber); Assert.Equal(80, inv.Total - inv.PaidAmount); }
        using (var b = Db(o, "other")) { var inv = await b.Invoices.SingleAsync(); Assert.Equal("INV-B", inv.InvoiceNumber); }
    }
}

