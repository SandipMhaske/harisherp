using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class SelfServiceOwnershipTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    public SelfServiceOwnershipTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private WebApplicationFactory<Program> NewApp()
    {
        var dbName = $"self-ownership-{Guid.NewGuid():N}";
        return _factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            var type = typeof(AppDbContext);
            var descriptors = services.Where(d =>
                d.ServiceType == type ||
                (d.ServiceType.IsGenericType &&
                 (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                  d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                 d.ServiceType.GetGenericArguments().Contains(type))).ToList();
            foreach (var d in descriptors) services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        }));
    }

    [Fact]
    public async Task SelfEndpoints_UseMappedEmployee_AndRejectAnotherEmployeeId()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var setup = await client.PostAsJsonAsync("/api/auth/setup",
            new { username = "owner_self", password = "password123", email = "owner_self@b.com", name = "Owner" });
        setup.EnsureSuccessStatusCode();
        var ownerToken = (await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Employees.AddRange(
                new Employee { Id = mine, LegacyId = "self-1", Name = "Mine", Active = true },
                new Employee { Id = other, LegacyId = "self-2", Name = "Other", Active = true });
            await db.SaveChangesAsync();
        }

        var created = await client.PostAsJsonAsync("/api/auth/accounts",
            new { username = "employee_self", password = "password123", email = "employee_self@b.com", name = "Employee", role = "Employee", employeeId = mine });
        created.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { username = "employee_self", password = "password123" });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var cross = await client.GetAsync($"/api/self?employeeId={other}");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);

        var own = await client.GetAsync($"/api/self?employeeId={mine}");
        own.EnsureSuccessStatusCode();
        Assert.Equal("Mine", (await own.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("employee").GetProperty("name").GetString());

        var leave = await client.PostAsJsonAsync("/api/self/leave",
            new { id = Guid.NewGuid(), employeeId = other, leaveTypeId = Guid.NewGuid(), fromDate = DateTime.UtcNow.Date, toDate = DateTime.UtcNow.Date, status = "pending", reason = "test" });
        leave.EnsureSuccessStatusCode();
        using var check = app.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(mine, Assert.Single(checkDb.LeaveRequests).EmployeeId);
    }

    [Fact]
    public async Task SelfEndpoints_RejectAccountsWithoutEmployeeMapping()
    {
        using var app = NewApp();
        var client = app.CreateClient();
        var setup = await client.PostAsJsonAsync("/api/auth/setup",
            new { username = "owner_unmapped", password = "password123", email = "owner_unmapped@b.com", name = "Owner" });
        setup.EnsureSuccessStatusCode();
        var token = (await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var res = await client.GetAsync($"/api/self?employeeId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }
}
