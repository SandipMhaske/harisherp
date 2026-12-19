using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Api.Controllers;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Seed;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class ErpPolicyHardeningTests
{
    private sealed class FakeTenant(string? key) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
    }

    private sealed class FakePolicy(ErpPolicySnapshot snapshot) : IErpPolicyService
    {
        public Task<ErpPolicySnapshot> GetAsync(CancellationToken ct = default) => Task.FromResult(snapshot);
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"erp-policy-{Guid.NewGuid():N}").Options);

    private static IErpPolicyService Policy(HrPolicy? hr = null) =>
        new FakePolicy(new ErpPolicySnapshot(hr ?? HrPolicy.Default));

    private static ControllerContext RequestContext(string tenant, string? idempotencyKey = null)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "user-1"), new Claim("tenant_id", tenant)], "test"))
        };
        if (idempotencyKey is not null) http.Request.Headers["Idempotency-Key"] = idempotencyKey;
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FakeTenant(tenant));
        http.RequestServices = services.BuildServiceProvider();
        return new ControllerContext { HttpContext = http };
    }

    [Fact]
    public async Task Leave_CreateEnforcesWorkingDayLimitNoticeAndOverlap()
    {
        await using var db = NewDb();
        var employee = new Employee { Name = "Asha" };
        var leaveType = new LeaveType { Name = "Casual" };
        db.Employees.Add(employee);
        db.LeaveTypes.Add(leaveType);
        db.Holidays.Add(new Holiday { Name = "Midweek", Date = new DateTime(2026, 1, 7) });
        await db.SaveChangesAsync();

        var policy = HrPolicy.Default with { MaxConsecutiveLeaveDays = 3, MinNoticeDays = 0 };
        var controller = new LeaveRequestsController(db, Policy(policy));

        // Mon 5 Jan - Fri 9 Jan 2026 has 4 working days (Wed 7 Jan is a holiday).
        var tooLong = await controller.Create(new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = new DateTime(2026, 1, 5), ToDate = new DateTime(2026, 1, 9)
        }, default);
        Assert.IsType<BadRequestObjectResult>(tooLong.Result);

        var created = await controller.Create(new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = new DateTime(2026, 1, 5), ToDate = new DateTime(2026, 1, 6)
        }, default);
        Assert.IsType<OkObjectResult>(created.Result);

        var overlap = await controller.Create(new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = new DateTime(2026, 1, 6), ToDate = new DateTime(2026, 1, 8)
        }, default);
        Assert.IsType<BadRequestObjectResult>(overlap.Result);
        Assert.Equal(1, await db.LeaveRequests.CountAsync());

        var noticePolicy = HrPolicy.Default with { MinNoticeDays = 5, MaxConsecutiveLeaveDays = 30 };
        var late = await new LeaveRequestsController(db, Policy(noticePolicy)).Create(new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = DateTime.UtcNow.Date.AddDays(1), ToDate = DateTime.UtcNow.Date.AddDays(2)
        }, default);
        Assert.IsType<BadRequestObjectResult>(late.Result);
    }

    [Fact]
    public async Task Leave_ApprovalConsumesBalanceAndRejectsShortage()
    {
        await using var db = NewDb();
        var employee = new Employee { Name = "Asha" };
        var leaveType = new LeaveType { Name = "Earned" };
        db.Employees.Add(employee);
        db.LeaveTypes.Add(leaveType);
        db.LeaveBalances.Add(new LeaveBalance
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id, Year = 2026,
            OpeningBalance = 5m, Used = 0m, Balance = 5m
        });
        await db.SaveChangesAsync();

        var controller = new LeaveRequestsController(db, Policy());
        var req = new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = new DateTime(2026, 1, 5), ToDate = new DateTime(2026, 1, 6)
        };
        var created = await controller.Create(req, default);
        var leave = Assert.IsType<OkObjectResult>(created.Result).Value as LeaveRequest;
        Assert.NotNull(leave);

        Assert.IsType<OkObjectResult>(await controller.Update(leave!.Id, new LeaveRequest { Status = "approved" }, default));
        var balance = await db.LeaveBalances.SingleAsync();
        Assert.Equal(2m, balance.Used);
        Assert.Equal(3m, balance.Balance);

        var large = await controller.Create(new LeaveRequest
        {
            EmployeeId = employee.Id, LeaveTypeId = leaveType.Id,
            FromDate = new DateTime(2026, 2, 2), ToDate = new DateTime(2026, 2, 6)
        }, default);
        var largeLeave = Assert.IsType<OkObjectResult>(large.Result).Value as LeaveRequest;
        Assert.NotNull(largeLeave);
        Assert.IsType<BadRequestObjectResult>(await controller.Update(largeLeave!.Id, new LeaveRequest { Status = "approved" }, default));
        Assert.Equal("pending", (await db.LeaveRequests.SingleAsync(l => l.Id == largeLeave.Id)).Status);
        Assert.Equal(3m, (await db.LeaveBalances.SingleAsync()).Balance);
    }

    [Fact]
    public async Task Attendance_ValidatesEmployeeStatusLocksAndBackdate()
    {
        await using var db = NewDb();
        var employee = new Employee { Name = "Asha" };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();

        var day = DateTime.UtcNow.Date;
        var controller = new AttendanceController(db, Policy());
        Assert.IsType<BadRequestObjectResult>((await controller.Upsert(new AttendanceRecord
        {
            EmployeeId = Guid.NewGuid(), Date = day, Status = "P"
        }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Upsert(new AttendanceRecord
        {
            EmployeeId = employee.Id, Date = day, Status = "X"
        }, default)).Result);

        var lockRow = new AttendanceLock { EmployeeId = employee.Id, FromDate = day, ToDate = day };
        db.AttendanceLocks.Add(lockRow);
        await db.SaveChangesAsync();
        Assert.IsType<BadRequestObjectResult>((await controller.Upsert(new AttendanceRecord
        {
            EmployeeId = employee.Id, Date = day, Status = "P"
        }, default)).Result);

        db.AttendanceLocks.Remove(lockRow);
        await db.SaveChangesAsync();
        var valid = await controller.Upsert(new AttendanceRecord { EmployeeId = employee.Id, Date = day, Status = "p" }, default);
        var row = Assert.IsType<OkObjectResult>(valid.Result).Value as AttendanceRecord;
        Assert.Equal("P", row!.Status);

        var backdatePolicy = HrPolicy.Default with { MaxBackdateAttendanceDays = 1 };
        var backdated = await new AttendanceController(db, Policy(backdatePolicy)).Upsert(new AttendanceRecord
        {
            EmployeeId = employee.Id, Date = day.AddDays(-5), Status = "P"
        }, default);
        Assert.IsType<BadRequestObjectResult>(backdated.Result);
    }

    [Fact]
    public async Task Advances_EnforceStatusAndOutstandingPolicies()
    {
        await using var db = NewDb();
        var employee = new Employee { Name = "Asha", MonthlySalary = 10000m };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();

        var strict = Policy(HrPolicy.Default with { MaxOutstandingAdvancesPerEmployee = 1, MaxAdvancePercentOfMonthlySalary = 20m });
        var controller = new AdvancesController(db, strict);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new Advance
        {
            EmployeeId = employee.Id, Amount = 5000m
        }, default)).Result);

        var created = await controller.Create(new Advance { EmployeeId = employee.Id, Amount = 1000m }, default);
        var advance = Assert.IsType<OkObjectResult>(created.Result).Value as Advance;
        Assert.Equal("pending", advance!.Status);

        Assert.IsType<BadRequestObjectResult>((await controller.Create(new Advance
        {
            EmployeeId = employee.Id, Amount = 10m
        }, default)).Result);
        Assert.IsType<BadRequestObjectResult>(await controller.Repay(advance.Id,
            new AdvanceRepaymentRequest(100m, DateTime.UtcNow.Date), default));

        Assert.IsType<BadRequestObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(Status: "bogus"), default));
        Assert.IsType<OkObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(Status: "approved"), default));
        Assert.IsType<OkObjectResult>(await controller.Repay(advance.Id,
            new AdvanceRepaymentRequest(100m, DateTime.UtcNow.Date), default));
        Assert.Equal("active", advance.Status);

        var lenient = new AdvancesController(db, Policy(HrPolicy.Default with { RequireApprovedAdvanceForRepayment = false }));
        var pending = await lenient.Create(new Advance { EmployeeId = employee.Id, Amount = 50m }, default);
        var p = Assert.IsType<OkObjectResult>(pending.Result).Value as Advance;
        Assert.IsType<OkObjectResult>(await lenient.Repay(p!.Id, new AdvanceRepaymentRequest(50m, DateTime.UtcNow.Date), default));
    }

    [Fact]
    public async Task PayrollRun_ApprovalRequiresSubmittedWhenConfigured_AndFinalizeRequiresApproved()
    {
        await using var db = NewDb();
        var period = new PayrollPeriod { Year = 2026, Month = 1 };
        var run = new PayrollRun { PayrollPeriodId = period.Id, Status = "draft" };
        db.PayrollPeriods.Add(period);
        db.PayrollRuns.Add(run);
        await db.SaveChangesAsync();

        var ctx = RequestContext("tenant-a");
        var strict = new PayrollRunsController(db, Policy(HrPolicy.Default with { RequireSubmittedRunBeforeApproval = true }))
        {
            ControllerContext = ctx
        };
        Assert.IsType<BadRequestObjectResult>(await strict.Finalize(run.Id, default));
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "approve-draft";
        Assert.IsType<BadRequestObjectResult>(await strict.Approve(run.Id, default));
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "submit-1";
        Assert.IsType<OkObjectResult>(await strict.Submit(run.Id, default));
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "approve-1";
        Assert.IsType<OkObjectResult>(await strict.Approve(run.Id, default));
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "finalize-1";
        Assert.IsType<OkObjectResult>(await strict.Finalize(run.Id, default));
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "approve-final";
        Assert.IsType<BadRequestObjectResult>(await strict.Approve(run.Id, default));
    }

    [Fact]
    public async Task Orders_ValidateItemsReferencesAndStatusTransitions()
    {
        await using var db = NewDb();
        var client = new Client { Name = "Kumar Stores" };
        var product = new Product { Name = "Widget", Rate = 10m };
        db.Clients.Add(client);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var controller = new OrdersController(db, null!);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new CreateSalesOrderRequest(), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new CreateSalesOrderRequest(
            ClientName: "Walk-in", Items: [new CreateSalesOrderItemRequest(ProductName: "X", Quantity: 0, Rate: 1)]), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new CreateSalesOrderRequest(
            ClientName: "Walk-in", Items: [new CreateSalesOrderItemRequest(ProductName: "X", Quantity: 1, Rate: 1, TaxPercent: 101)]), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new CreateSalesOrderRequest(
            ClientId: Guid.NewGuid(), Items: [new CreateSalesOrderItemRequest(ProductName: "X", Quantity: 1, Rate: 1)]), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new CreateSalesOrderRequest(
            ClientName: "Walk-in", Items: [new CreateSalesOrderItemRequest(ProductId: Guid.NewGuid(), Quantity: 1, Rate: 1)]), default)).Result);
        Assert.Equal(0, await db.SalesOrders.CountAsync());

        var created = await controller.Create(new CreateSalesOrderRequest(
            ClientId: client.Id,
            Items: [new CreateSalesOrderItemRequest(ProductId: product.Id, ProductName: "Client spoof", Quantity: 2, Rate: 10, TaxPercent: 18)]), default);
        var ok = Assert.IsType<CreatedAtActionResult>(created.Result);
        var dto = Assert.IsType<SalesOrderDto>(ok.Value);
        Assert.Equal("Kumar Stores", dto.ClientName);
        Assert.Equal("Widget", dto.Items.Single().ProductName);
        Assert.Equal(20m, dto.Total);

        Assert.IsType<BadRequestObjectResult>((await controller.Update(dto.Id, new CreateSalesOrderRequest(Status: "bogus"), default)).Result);
        Assert.IsType<OkObjectResult>((await controller.Update(dto.Id, new CreateSalesOrderRequest(Status: "confirmed"), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Update(dto.Id, new CreateSalesOrderRequest(Status: "converted"), default)).Result);
    }

    [Fact]
    public async Task DirectEntityControllers_ValidateRecurringPayrollPeriodsProductsBranchesAndSalaryPayments()
    {
        await using var db = NewDb();

        var recurring = new RecurringController(db, null!, new FakeTenant("tenant-a"));
        Assert.IsType<BadRequestObjectResult>((await recurring.Create(new RecurringInvoice { Name = " " }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await recurring.Create(new RecurringInvoice { Name = "Rent", Frequency = "hourly" }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await recurring.Create(new RecurringInvoice { Name = "Rent", EndMode = "maxOccurrences", MaxOccurrences = 0 }, default)).Result);
        var createdTpl = await recurring.Create(new RecurringInvoice { Name = " Rent ", Frequency = "MONTHLY", Interval = 0 }, default);
        var tpl = Assert.IsType<OkObjectResult>(createdTpl.Result).Value as RecurringInvoice;
        Assert.Equal("Rent", tpl!.Name);
        Assert.Equal("monthly", tpl.Frequency);
        Assert.Equal(1, tpl.Interval);
        Assert.Equal(1, await db.RecurringInvoices.CountAsync());

        var periods = new PayrollPeriodsController(db);
        Assert.IsType<BadRequestObjectResult>((await periods.Create(new PayrollPeriod { Year = 2026, Month = 13 }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await periods.Create(new PayrollPeriod { Year = 1999, Month = 1 }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await periods.Create(new PayrollPeriod { Year = 2026, Month = 1, Status = "weird" }, default)).Result);
        var periodCreated = await periods.Create(new PayrollPeriod { Year = 2026, Month = 1, Status = "OPEN" }, default);
        var period = Assert.IsType<OkObjectResult>(periodCreated.Result).Value as PayrollPeriod;
        Assert.Equal("open", period!.Status);
        Assert.IsType<BadRequestObjectResult>((await periods.Create(new PayrollPeriod { Year = 2026, Month = 1 }, default)).Result);
        Assert.IsType<BadRequestObjectResult>(await periods.Update(period.Id, new UpdatePayrollPeriodRequest(Status: "archived"), default));
        Assert.IsType<OkObjectResult>(await periods.Update(period.Id, new UpdatePayrollPeriodRequest(Status: "closed"), default));

        var products = new ProductsController(db);
        Assert.IsType<BadRequestObjectResult>((await products.Create(new CreateProductRequest("Bad", PurchasePrice: -1m), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await products.Create(new CreateProductRequest("Bad", TaxPercent: 101m), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await products.Create(new CreateProductRequest("Bad", ShelfLifeDays: -1), default)).Result);
        var productCreated = await products.Create(new CreateProductRequest(" Good ", SellingPrice: 10m, TaxPercent: 18m, ShelfLifeDays: 30), default);
        var product = Assert.IsType<ProductDto>(Assert.IsType<CreatedAtActionResult>(productCreated.Result).Value);
        Assert.Equal("Good", product.Name);
        Assert.IsType<BadRequestObjectResult>((await products.Update(product.Id, new UpdateProductRequest(TaxPercent: 150m), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await products.Update(product.Id, new UpdateProductRequest(Name: "  "), default)).Result);
        Assert.IsType<OkObjectResult>((await products.Update(product.Id, new UpdateProductRequest(SellingPrice: 12m, TaxPercent: 12m), default)).Result);

        var branches = new BranchesController(db);
        var branchCreated = await branches.Create(new Branch { Name = " HQ " }, default);
        var branch = Assert.IsType<OkObjectResult>(branchCreated.Result).Value as Branch;
        Assert.Equal("HQ", branch!.Name);
        Assert.IsType<OkObjectResult>(await branches.Update(branch.Id, new UpdateBranchRequest(Name: "Head Office"), default));
        Assert.True((await db.Branches.SingleAsync(b => b.Id == branch.Id)).Active);
        Assert.IsType<BadRequestObjectResult>(await branches.Update(branch.Id, new UpdateBranchRequest(Name: "  "), default));
        Assert.IsType<OkObjectResult>(await branches.Update(branch.Id, new UpdateBranchRequest(Active: false), default));
        Assert.False((await db.Branches.SingleAsync(b => b.Id == branch.Id)).Active);

        var ctx = RequestContext("tenant-a", "sp-bad-1");
        var salary = new SalaryPaymentsController(db) { ControllerContext = ctx };
        Assert.IsType<BadRequestObjectResult>((await salary.Create(new SalaryPayment { EmployeeId = Guid.NewGuid(), Amount = 0m }, default)).Result);
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "sp-bad-2";
        Assert.IsType<BadRequestObjectResult>((await salary.Create(new SalaryPayment { EmployeeId = Guid.NewGuid(), Amount = 10m, Status = "bogus" }, default)).Result);
        ctx.HttpContext.Request.Headers["Idempotency-Key"] = "sp-ok";
        var clientId = Guid.NewGuid();
        var paid = await salary.Create(new SalaryPayment
        {
            Id = clientId, EmployeeId = Guid.NewGuid(), Amount = 500m, Status = "PAID", Mode = " Cash "
        }, default);
        var payment = Assert.IsType<OkObjectResult>(paid.Result).Value as SalaryPayment;
        Assert.NotEqual(clientId, payment!.Id);
        Assert.Equal("paid", payment.Status);
        Assert.Equal("Cash", payment.Mode);
        Assert.Equal(500m, payment.Amount);
    }

    [Fact]
    public void KeyControllers_HaveModuleEntitlementGates()
    {
        var expected = new Dictionary<Type, string>
        {
            [typeof(EmployeesController)] = "hr",
            [typeof(LeaveRequestsController)] = "hr",
            [typeof(SelfController)] = "hr",
            [typeof(AttendanceController)] = "hr",
            [typeof(AdvancesController)] = "hr",
            [typeof(PayrollRunsController)] = "payroll",
            [typeof(PayrollSettlementsController)] = "payroll",
            [typeof(ProductsController)] = "products",
            [typeof(ClientsController)] = "clients",
            [typeof(OrdersController)] = "billing",
            [typeof(InvoicesController)] = "billing",
            [typeof(PurchaseOrdersController)] = "purchases",
            [typeof(CrmController)] = "clients",
            [typeof(ProjectsController)] = "clients",
            [typeof(ManufacturingController)] = "inventory",
            [typeof(GodownsController)] = "godowns",
            [typeof(BatchesController)] = "batches",
            [typeof(ReceiptsController)] = "receipts",
            [typeof(DeliveriesController)] = "delivery",
            [typeof(ReportsController)] = "reports",
            [typeof(Gstr2bController)] = "gst",
            [typeof(JournalController)] = "accounting",
            [typeof(RecurringController)] = "recurring",
            [typeof(SalesmanController)] = "salesman"
        };
        foreach (var (type, module) in expected)
        {
            var attr = type.GetCustomAttribute<RequireModuleAttribute>(inherit: true);
            Assert.True(attr is not null, $"{type.Name} is missing RequireModule");
            Assert.Equal($"module:{module}", attr!.Policy);
        }
    }

    [Fact]
    public async Task Seeder_IncludesAllPolicyDefaultsAsPlatformConfig()
    {
        await using var db = NewDb();
        await FoundationSeeder.SeedAsync(db);
        var keys = await db.ConfigurationEntries
            .Where(e => e.Scope == ConfigurationScopes.Platform && e.TenantKey == null)
            .Select(e => e.Key).ToListAsync();
        foreach (var (key, _) in ErpPolicies.PlatformDefaults)
            Assert.Contains(key, keys);
    }

    [Fact]
    public async Task SharedDatabase_ResolverStillReadsPlatformDefaultsAndTenantOverride()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"shared-policy-{Guid.NewGuid():N}").Options;
        await using (var seedDb = new AppDbContext(options))
        {
            seedDb.ConfigurationEntries.Add(new ConfigurationEntry
            {
                TenantKey = null, Scope = ConfigurationScopes.Platform, Key = ErpPolicies.LeaveMaxConsecutiveDays,
                ValueJson = "30", IsActive = true
            });
            await seedDb.SaveChangesAsync();
        }

        var acme = new SharedTenant("acme");
        await using (var db = new AppDbContext(options, tenant: acme))
        {
            db.ConfigurationEntries.Add(new ConfigurationEntry
            {
                TenantKey = "acme", Scope = ConfigurationScopes.Tenant, ScopeRef = "acme",
                Key = ErpPolicies.LeaveMaxConsecutiveDays, ValueJson = "7", IsActive = true
            });
            await db.SaveChangesAsync();
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Localization:Country", "IN")]).Build();
        await using (var db = new AppDbContext(options, tenant: acme))
        {
            var resolver = new ConfigurationResolver(db, new Microsoft.Extensions.Caching.Memory.MemoryCache(
                new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), acme);
            var service = new ErpPolicyService(resolver, db, acme, config);
            Assert.Equal(7, (await service.GetAsync()).Hr.MaxConsecutiveLeaveDays);
        }

        var beta = new SharedTenant("beta");
        await using (var db = new AppDbContext(options, tenant: beta))
        {
            var resolver = new ConfigurationResolver(db, new Microsoft.Extensions.Caching.Memory.MemoryCache(
                new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), beta);
            var service = new ErpPolicyService(resolver, db, beta, config);
            Assert.Equal(30, (await service.GetAsync()).Hr.MaxConsecutiveLeaveDays);
        }
    }

    private sealed class SharedTenant(string key) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
        public bool SharedDatabase => true;
    }
}
