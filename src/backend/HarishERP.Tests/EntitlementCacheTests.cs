using HarishERP.Api.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace HarishERP.Tests;

public class EntitlementCacheTests
{
    [Fact]
    public async Task Denied_result_is_cached_per_tenant_and_module()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tenancy:EnabledModules"] = "clients"
        }).Build();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new LiveEntitlementService(config, cache);

        Assert.False(await service.IsModuleEnabledAsync("acme", "clients", default));
        Assert.True(cache.TryGetValue(LiveEntitlementService.CacheKey("acme", "clients"), out bool cached));
        Assert.False(cached);
    }

    [Fact]
    public async Task Unconfigured_modules_stay_allowed_for_on_prem()
    {
        var config = new ConfigurationBuilder().Build();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new LiveEntitlementService(config, cache);

        Assert.True(await service.IsModuleEnabledAsync("acme", "clients", default));
        Assert.Equal(0, cache.Count);
    }
}
