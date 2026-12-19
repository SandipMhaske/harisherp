using System.Reflection;
using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Api.Controllers;
using HarishERP.Api.Hubs;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class SecurityTests
{
    private static readonly Dictionary<(Type Controller, string Action), string> PermissionProtectedActions = new()
    {
        [(typeof(AuthController), "Accounts")] = "staff.edit",
        [(typeof(AuthController), "Audit")] = "audit.view",
        [(typeof(EmployeesController), "List")] = "staff.view",
        [(typeof(EmployeesController), "Create")] = "staff.edit",
        [(typeof(EmployeesController), "Delete")] = "staff.delete",
        [(typeof(PayrollRunsController), "Approve")] = "payroll.approve",
        [(typeof(PayrollReportsController), "Register")] = "report.view",
        [(typeof(PayrollReportsController), "Audit")] = "audit.view"
    };

    [Fact]
    public void AllNonAuthControllers_RequireAuthorization()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true }
                        && t.Name.EndsWith("Controller", StringComparison.Ordinal)
                        && t != typeof(AuthController)
                        && t != typeof(SystemController)) // health/version are intentionally public
            .ToList();

        Assert.NotEmpty(controllers);
        var missing = controllers.Where(t => !t.GetCustomAttributes<AuthorizeAttribute>().Any())
            .Select(t => t.Name).ToList();
        Assert.True(missing.Count == 0, "Unprotected controllers: " + string.Join(", ", missing));
    }

    [Fact]
    public void SensitiveActions_RequireExpectedPermission()
    {
        foreach (var ((controller, name), permission) in PermissionProtectedActions)
        {
            var method = controller.GetMethod(name)
                ?? throw new Exception($"Missing action {controller.Name}.{name}");
            var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorize);
            Assert.Equal(permission, authorize!.Policy);
        }
    }

    [Fact]
    public void OwnerOnlyAuthActions_StillRequireOwnerRole()
    {
        foreach (var name in new[] { "SetRole", "DeleteAccount" })
        {
            var method = typeof(AuthController).GetMethod(name)
                ?? throw new Exception($"Missing auth action {name}");
            var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorize);
            Assert.Equal("Owner", authorize!.Roles);
        }
    }

    [Fact]
    public void ErpHub_RequiresAuthentication()
    {
        Assert.NotNull(typeof(ErpHub).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public void RequirePermissionAttributes_UseRegisteredPolicies()
    {
        var used = typeof(Program).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true }
                        && t.Name.EndsWith("Controller", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetCustomAttributes<RequirePermissionAttribute>())
            .Select(a => a.Policy)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(used);
        var unknown = used.Where(p => !Permissions.All.Contains(p, StringComparer.Ordinal)).ToList();
        Assert.True(unknown.Count == 0, "Unregistered policies: " + string.Join(", ", unknown));
    }

    [Fact]
    public async Task JsonExport_ExcludesIdentityAndTokenSecrets()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"export-secrets-{Guid.NewGuid()}").Options);
        db.Users.Add(new ApplicationUser { UserName = "owner", TotpSecret = "TOTP_SECRET_SENTINEL" });
        db.RefreshTokens.Add(new RefreshToken
        {
            Token = "REFRESH_TOKEN_SENTINEL", UserId = "owner", ExpiresAtUtc = DateTime.UtcNow.AddDays(1)
        });
        await db.SaveChangesAsync();

        var response = await new ExportController(db).Export(default);
        var json = JsonSerializer.Serialize(Assert.IsType<OkObjectResult>(response).Value);

        Assert.DoesNotContain("TOTP_SECRET_SENTINEL", json);
        Assert.DoesNotContain("REFRESH_TOKEN_SENTINEL", json);
        Assert.DoesNotContain("totpSecret", json);
        Assert.DoesNotContain("refreshToken", json);
    }
}
