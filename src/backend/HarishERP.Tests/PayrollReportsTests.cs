using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public sealed class PayrollReportsTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public PayrollReportsTests()
    {
        var dbName = "payroll-reports-" + Guid.NewGuid().ToString("N");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.ConfigureServices(s =>
            {
                var type = typeof(AppDbContext);
                var descriptors = s.Where(d =>
                    d.ServiceType == type ||
                    (d.ServiceType.IsGenericType &&
                     (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                      d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                     d.ServiceType.GetGenericArguments().Contains(type))).ToList();
                foreach (var d in descriptors) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
            }));
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<string> SetupAuth(string username = "owner_payroll")
    {
        await _client.PostAsJsonAsync("/api/auth/setup", new { username, password = "password123", email = username + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username, password = "password123" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("accessToken").GetString() ?? "";
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return token;
    }

    private async Task Seed(Action<AppDbContext> action)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        action(db);
        await db.SaveChangesAsync();
    }

    private static (Guid EmployeeId, Guid PeriodId, Guid RunId) SeedFinalizedRun(AppDbContext db, string month = "2026-10")
    {
        var employeeId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var parts = month.Split('-');
        db.Employees.Add(new Employee { Id = employeeId, LegacyId = "emp-1", Name = "Asha", Active = true });
        db.PayrollPeriods.Add(new PayrollPeriod { Id = periodId, Year = int.Parse(parts[0]), Month = int.Parse(parts[1]) });
        db.PayrollRuns.Add(new PayrollRun
        {
            Id = runId,
            LegacyId = "run-1",
            PayrollPeriodId = periodId,
            Status = "finalized",
            FinalizedAt = new DateTime(int.Parse(parts[0]), int.Parse(parts[1]), 1, 0, 0, 0, DateTimeKind.Utc),
            TotalGrossEarnings = 100m,
            TotalDeductions = 20m,
            TotalNetPay = 80m
        });
        return (employeeId, periodId, runId);
    }

    [Fact]
    public async Task Register_ReturnsLegacyShapeAndRoundedTotals()
    {
        await SetupAuth();
        await Seed(db =>
        {
            var seeded = SeedFinalizedRun(db);
            db.Payslips.Add(new Payslip
            {
                PayrollRunId = seeded.RunId,
                EmployeeId = seeded.EmployeeId,
                EmployeeName = "Asha",
                Department = "Sales",
                Designation = "Executive",
                PaidDays = 26,
                UnpaidDays = 0,
                Gross = 60.005m,
                Deductions = 10.005m,
                Net = 50m,
                BreakdownJson = "{}"
            });
        });

        var response = await _client.GetAsync("/api/payroll-reports/register?from=2026-10&to=2026-10");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("2026-10", body.GetProperty("from").GetString());
        Assert.Equal("2026-10", body.GetProperty("to").GetString());
        var row = body.GetProperty("rows")[0];
        Assert.Equal("run-1", row.GetProperty("runId").GetString());
        Assert.Equal("emp-1", row.GetProperty("employeeId").GetString());
        Assert.Equal("Asha", row.GetProperty("employeeName").GetString());
        Assert.Equal(26, row.GetProperty("paidDays").GetDecimal());
        Assert.Equal(60.01m, body.GetProperty("totals").GetProperty("grossEarnings").GetDecimal());
        Assert.Equal(10.01m, body.GetProperty("totals").GetProperty("totalDeductions").GetDecimal());
        Assert.Equal(50m, body.GetProperty("totals").GetProperty("netPayable").GetDecimal());
    }

    [Fact]
    public async Task Departments_GroupsSnapshotsAndAverages()
    {
        await SetupAuth();
        await Seed(db =>
        {
            var seeded = SeedFinalizedRun(db);
            var second = Guid.NewGuid();
            var third = Guid.NewGuid();
            db.Employees.AddRange(
                new Employee { Id = second, LegacyId = "emp-2", Name = "Ravi", Active = true },
                new Employee { Id = third, LegacyId = "emp-3", Name = "Meera", Active = true });
            db.Payslips.AddRange(
                new Payslip { PayrollRunId = seeded.RunId, EmployeeId = seeded.EmployeeId, EmployeeName = "Asha", Department = "Sales", Gross = 100m, Deductions = 10m, Net = 100m },
                new Payslip { PayrollRunId = seeded.RunId, EmployeeId = second, EmployeeName = "Ravi", Department = "Sales", Gross = 200m, Deductions = 20m, Net = 200m },
                new Payslip { PayrollRunId = seeded.RunId, EmployeeId = third, EmployeeName = "Meera", Department = "", Gross = 50m, Deductions = 5m, Net = 50m });
        });

        var response = await _client.GetAsync("/api/payroll-reports/departments?from=2026-10&to=2026-10");
        response.EnsureSuccessStatusCode();
        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows");

        Assert.Equal(2, rows.GetArrayLength());
        Assert.Equal("Sales", rows[0].GetProperty("department").GetString());
        Assert.Equal(2, rows[0].GetProperty("headcount").GetInt32());
        Assert.Equal(1, rows[0].GetProperty("monthsPaid").GetInt32());
        Assert.Equal(150m, rows[0].GetProperty("averagePerHead").GetDecimal());
        Assert.Equal("Unassigned", rows[1].GetProperty("department").GetString());
    }

    [Fact]
    public async Task Summary_UsesLegacyFiscalYearQuirk()
    {
        await SetupAuth();
        await Seed(db =>
        {
            var first = SeedFinalizedRun(db, "2026-10");
            var second = SeedFinalizedRun(db, "2025-10");
            db.Payslips.Add(new Payslip { PayrollRunId = first.RunId, EmployeeId = first.EmployeeId, Gross = 100m, Net = 100m });
            db.Payslips.Add(new Payslip { PayrollRunId = second.RunId, EmployeeId = second.EmployeeId, Gross = 100m, Net = 100m });
        });

        var response = await _client.GetAsync("/api/payroll-reports/summary?year=2026");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        var fyStart = DateTime.UtcNow.Month >= 4 ? 2026 : 2025;
        Assert.Equal($"{fyStart}-{fyStart + 1}", body.GetProperty("financialYear").GetString());
        Assert.Equal(1, body.GetProperty("ytd").GetProperty("months").GetInt32());
        Assert.Equal(80m, body.GetProperty("ytd").GetProperty("netPayable").GetDecimal());
        Assert.Equal(1, body.GetProperty("financialYearTotal").GetProperty("months").GetInt32());
        Assert.Equal(80m, body.GetProperty("financialYearTotal").GetProperty("netPayable").GetDecimal());
    }

    [Fact]
    public async Task Payments_ReconcilesStatuses()
    {
        await SetupAuth();
        await Seed(db =>
        {
            var seeded = SeedFinalizedRun(db);
            db.Payslips.Add(new Payslip { PayrollRunId = seeded.RunId, EmployeeId = seeded.EmployeeId, EmployeeName = "Asha", Net = 1000m });
            db.SalaryPayments.AddRange(
                new SalaryPayment { PayrollRunId = seeded.RunId, EmployeeId = seeded.EmployeeId, Amount = 600m, Status = "paid", Method = "Bank Transfer", NetPayable = 1000m },
                new SalaryPayment { PayrollRunId = seeded.RunId, EmployeeId = seeded.EmployeeId, Amount = 100m, Status = "failed", Method = "Bank Transfer", NetPayable = 100m },
                new SalaryPayment { PayrollRunId = seeded.RunId, EmployeeId = seeded.EmployeeId, Amount = 100m, Status = "pending", Method = "Bank Transfer", NetPayable = 100m });
        });

        var response = await _client.GetAsync("/api/payroll-reports/payments?month=2026-10");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var row = body.GetProperty("rows")[0];

        Assert.Equal(1000m, row.GetProperty("netPayable").GetDecimal());
        Assert.Equal(600m, row.GetProperty("paid").GetDecimal());
        Assert.Equal(400m, row.GetProperty("outstanding").GetDecimal());
        Assert.Equal(1, row.GetProperty("failedCount").GetInt32());
        Assert.Equal(1, row.GetProperty("pendingCount").GetInt32());
        Assert.Equal(400m, body.GetProperty("totals").GetProperty("outstanding").GetDecimal());
    }

    [Fact]
    public async Task Audit_RequiresAuditViewPermissionAndFiltersPayrollResources()
    {
        await SetupAuth();
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        await Seed(db =>
        {
            db.AuditLogs.AddRange(
                new AuditLog { CreatedAtUtc = DateTime.UtcNow, Action = "POST", Resource = "payroll-runs", UserName = "owner", Summary = "run finalized", StatusCode = 200 },
                new AuditLog { CreatedAtUtc = DateTime.UtcNow, Action = "GET", Resource = "clients", UserName = "owner", Summary = "ignored", StatusCode = 200 });
        });

        var ownerResponse = await _client.GetAsync($"/api/payroll-reports/audit?from={today}&to={today}");
        ownerResponse.EnsureSuccessStatusCode();
        var body = await ownerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var entries = body.GetProperty("entries");
        Assert.Equal(1, entries.GetArrayLength());
        Assert.Equal("POST", entries[0].GetProperty("method").GetString());
        Assert.Equal("payroll-runs", entries[0].GetProperty("resource").GetString());

        var employeeCreated = await _client.PostAsJsonAsync("/api/auth/accounts",
            new { username = "employee_payroll", password = "password123", email = "employee_payroll@b.com", name = "Employee", role = "Employee" });
        employeeCreated.EnsureSuccessStatusCode();
        var employeeLogin = await _client.PostAsJsonAsync("/api/auth/login", new { username = "employee_payroll", password = "password123" });
        employeeLogin.EnsureSuccessStatusCode();
        var employeeBody = await employeeLogin.Content.ReadFromJsonAsync<JsonElement>();
        var employeeToken = employeeBody.GetProperty("accessToken").GetString() ?? "";
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", employeeToken);

        var forbidden = await _client.GetAsync($"/api/payroll-reports/audit?from={today}&to={today}");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
