using HarishERP.Api.Controllers;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Seed;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace HarishERP.Tests;

public sealed class ErpPolicySqlServerTests
{
    private sealed class FixedTenant(string key) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
    }

    [Fact]
    public async Task PoliciesSeedResolveAndEnforceHrRules_on_real_sql_server()
    {
        var dbName = $"HarishERP_PolicySql_{Guid.NewGuid():N}";
        var cs = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options;
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("Localization:Country", "IN")]).Build();

        try
        {
            await using (var setup = new AppDbContext(options))
            {
                await setup.Database.MigrateAsync();
                await FoundationSeeder.SeedAsync(setup);
                Assert.True(await setup.ConfigurationEntries.AnyAsync(e =>
                    e.Scope == ConfigurationScopes.Platform && e.Key == ErpPolicies.LeaveMaxConsecutiveDays &&
                    e.TenantKey == null));
            }

            var acme = new FixedTenant("acme");
            var beta = new FixedTenant("beta");
            Guid employeeId;
            Guid leaveTypeId;
            Guid firstLeaveId;

            await using (var db = new AppDbContext(options, tenant: acme))
            {
                db.ConfigurationEntries.Add(new ConfigurationEntry
                {
                    Scope = ConfigurationScopes.Tenant,
                    ScopeRef = "acme",
                    Key = ErpPolicies.LeaveMaxConsecutiveDays,
                    ValueJson = "2",
                    IsActive = true
                });
                var employee = new Employee { Name = "Asha", MonthlySalary = 30000m };
                var leaveType = new LeaveType { Name = "Casual", DaysPerYear = 12 };
                db.Employees.Add(employee);
                db.LeaveTypes.Add(leaveType);
                await db.SaveChangesAsync();
                employeeId = employee.Id;
                leaveTypeId = leaveType.Id;
                db.LeaveBalances.Add(new LeaveBalance
                {
                    EmployeeId = employeeId,
                    LeaveTypeId = leaveTypeId,
                    Year = 2026,
                    OpeningBalance = 5m,
                    Balance = 5m
                });
                await db.SaveChangesAsync();

                var resolver = new ConfigurationResolver(db, new MemoryCache(new MemoryCacheOptions()), acme);
                var policy = new ErpPolicyService(resolver, db, acme, config);
                Assert.Equal(2, (await policy.GetAsync()).Hr.MaxConsecutiveLeaveDays);

                var controller = new LeaveRequestsController(db, policy);
                var tooLong = await controller.Create(new LeaveRequest
                {
                    EmployeeId = employeeId,
                    LeaveTypeId = leaveTypeId,
                    FromDate = new DateTime(2026, 1, 5),
                    ToDate = new DateTime(2026, 1, 7)
                }, default);
                var rejected = Assert.IsType<BadRequestObjectResult>(tooLong.Result);
                Assert.Contains("2-day", rejected.Value!.ToString());

                var created = await controller.Create(new LeaveRequest
                {
                    EmployeeId = employeeId,
                    LeaveTypeId = leaveTypeId,
                    FromDate = new DateTime(2026, 1, 5),
                    ToDate = new DateTime(2026, 1, 6)
                }, default);
                var leave = Assert.IsType<OkObjectResult>(created.Result).Value as LeaveRequest;
                Assert.NotNull(leave);
                firstLeaveId = leave!.Id;

                Assert.IsType<OkObjectResult>(await controller.Update(firstLeaveId, new LeaveRequest { Status = "approved" }, default));
            }

            await using (var verify = new AppDbContext(options, tenant: acme))
            {
                var leave = await verify.LeaveRequests.SingleAsync(l => l.Id == firstLeaveId);
                Assert.Equal("approved", leave.Status);
                var balance = await verify.LeaveBalances.SingleAsync(b => b.EmployeeId == employeeId);
                Assert.Equal(2m, balance.Used);
                Assert.Equal(3m, balance.Balance);
                // Isolation: no beta rows exist and tenant A rows are hidden from beta.
            }

            await using (var dbB = new AppDbContext(options, tenant: beta))
            {
                Assert.Equal(0, await dbB.LeaveRequests.CountAsync());
                Assert.Equal(0, await dbB.Employees.CountAsync());
                var resolver = new ConfigurationResolver(dbB, new MemoryCache(new MemoryCacheOptions()), beta);
                var policy = new ErpPolicyService(resolver, dbB, beta, config);
                Assert.Equal(30, (await policy.GetAsync()).Hr.MaxConsecutiveLeaveDays);
            }
        }
        finally
        {
            await using var cleanup = new AppDbContext(options, tenant: new FixedTenant("acme"));
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
