using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;

namespace HarishERP.Tests;

public class TenantContextTests
{
    [Fact]
    public void TenantKey_UsesClaimWhenPresent()
    {
        var ctx = NewContext(claimTenant: "tenant-a", configuredTenant: null);
        Assert.Equal("tenant-a", ctx.TenantKey);
    }

    [Fact]
    public void TenantKey_RejectsClaimMismatch()
    {
        var ctx = NewContext(claimTenant: "tenant-b", configuredTenant: "tenant-a");
        Assert.Throws<InvalidOperationException>(() => _ = ctx.TenantKey);
    }

    [Fact]
    public void TenantKey_FallsBackToConfiguredWhenClaimMissing()
    {
        var ctx = NewContext(claimTenant: null, configuredTenant: "tenant-a");
        Assert.Equal("tenant-a", ctx.TenantKey);
    }

    private static TenantContext NewContext(string? claimTenant, string? configuredTenant)
    {
        var http = new DefaultHttpContext();
        if (claimTenant is not null)
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant_id", claimTenant)], "test"));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configuredTenant is null ? [] : [new KeyValuePair<string, string?>("Tenancy:Key", configuredTenant)])
            .Build();

        return new TenantContext(new HttpContextAccessor { HttpContext = http }, config);
    }
}
