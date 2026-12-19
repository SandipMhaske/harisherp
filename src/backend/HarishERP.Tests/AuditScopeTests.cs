using System.Text.Json;
using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class AuditScopeTests
{
    [Fact]
    public async Task Audit_list_hides_other_tenant_rows()
    {
        await using var db = NewDb("tenant-a");
        db.AuditLogs.AddRange(
            new AuditLog { TenantKey = "tenant-a", Action = "mine", Resource = "clients", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow },
            new AuditLog { TenantKey = "tenant-b", Action = "theirs", Resource = "clients", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await new AuditController(db, new FixedTenant("tenant-a")).List(null, null, null, null, 1, 100, default));
        var json = JsonSerializer.Serialize(result.Value);
        Assert.Contains("mine", json);
        Assert.DoesNotContain("theirs", json);
    }

    [Fact]
    public async Task Shared_database_audit_excludes_unowned_legacy_rows()
    {
        await using var db = NewDb("tenant-a", shared: true);
        db.AuditLogs.AddRange(
            new AuditLog { TenantKey = "tenant-a", Action = "mine", Resource = "clients", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow },
            new AuditLog { TenantKey = null, Action = "legacy", Resource = "clients", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = Assert.IsType<OkObjectResult>(await new AuditController(db, new FixedTenant("tenant-a", shared: true)).List(null, null, null, null, 1, 100, default));
        var json = JsonSerializer.Serialize(result.Value);
        Assert.Contains("mine", json);
        Assert.DoesNotContain("legacy", json);
    }

    [Fact]
    public async Task Payroll_audit_hides_other_tenant_rows()
    {
        await using var db = NewDb("tenant-a");
        db.AuditLogs.AddRange(
            new AuditLog { TenantKey = "tenant-a", Action = "POST", Resource = "payroll-runs", Summary = "mine-row", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow },
            new AuditLog { TenantKey = "tenant-b", Action = "POST", Resource = "payroll-runs", Summary = "other-row", StatusCode = 200, CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var result = Assert.IsType<OkObjectResult>(await new PayrollReportsController(db, new FixedTenant("tenant-a")).Audit(today, today, null, default));
        var json = JsonSerializer.Serialize(result.Value);
        Assert.Contains("mine-row", json);
        Assert.DoesNotContain("other-row", json);
        Assert.Equal(1, JsonDocument.Parse(json).RootElement.GetProperty("entries").GetArrayLength());
    }

    private static AppDbContext NewDb(string tenant, bool shared = false) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase($"audit-scope-{Guid.NewGuid():N}").Options,
        tenant: new FixedTenant(tenant, shared));

    private sealed class FixedTenant(string tenant, bool shared = false) : ITenantContext
    {
        public string? TenantKey => tenant;
        public string? BranchId => null;
        public bool SharedDatabase => shared;
    }
}
