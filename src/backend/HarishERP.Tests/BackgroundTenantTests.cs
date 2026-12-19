using HarishERP.Api.Services;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace HarishERP.Tests;

public class BackgroundTenantTests
{
    [Fact]
    public async Task Single_tenant_mode_uses_default_scope()
    {
        var config = new ConfigurationBuilder().Build();
        var keys = await BackgroundTenants.ResolveAsync(config, default);
        Assert.Equal(new string?[] { null }, keys);
    }

    [Fact]
    public async Task Saas_mode_without_platform_connection_has_no_tenants()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tenancy:DatabaseTemplate"] = "Server=.;Database={database};Trusted_Connection=True;",
            ["ConnectionStrings:Default"] = "Server=.;Database=Default;Trusted_Connection=True;"
        }).Build();
        var keys = await BackgroundTenants.ResolveAsync(config, default);
        Assert.Empty(keys);
    }

    [Fact]
    public void Ambient_tenant_override_selects_tenant_database_and_restores()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tenancy:DatabaseTemplate"] = "Server=.;Database={database};Trusted_Connection=True;",
            ["ConnectionStrings:Default"] = "default-connection"
        }).Build();
        var tenant = new TenantContext(new HttpContextAccessor(), config);

        using (TenantContext.UseTenant("acme"))
        {
            Assert.Equal("acme", tenant.TenantKey);
            Assert.Equal("Server=.;Database=HarishERP_acme;Trusted_Connection=True;", tenant.ConnectionString);
        }

        Assert.Null(tenant.TenantKey);
        Assert.Equal("default-connection", tenant.ConnectionString);
    }
}
