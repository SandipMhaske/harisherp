using HarishERP.Api.Controllers;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace HarishERP.Tests;

public class EffectiveConfigurationTests
{
    private sealed class FakeTenants(string? key) : ITenantContext
    {
        public string? TenantKey => key; public string? BranchId => null;
    }

    private sealed class FakeService(EffectiveConfigurationPreviewDto? preview) : IEffectiveConfigurationService
    {
        public Task<EffectiveConfigurationPreviewDto?> GetPreviewAsync(CancellationToken ct) => Task.FromResult(preview);
    }

    private static EffectiveConfigurationPreviewDto Preview() => EffectiveConfigurationService.Compare(
        "acme", "fmcg-wholesale-distribution", "1.0.0", "1.0.0", "professional",
        """["clients","billing"]""", """{"currency":"INR"}""",
        """["clients","billing"]""", """{"currency":"INR"}""");

    private static EffectiveConfigurationService Service(Dictionary<string, string?> settings, string? tenantKey)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new EffectiveConfigurationService(configuration, new FakeTenants(tenantKey));
    }

    [Fact]
    public void Compare_ShowsBothSourcesWithoutResolvingPrecedence()
    {
        var result = EffectiveConfigurationService.Compare(
            "acme", "fmcg-wholesale-distribution", "1.0.0", "2.0.0", "basic",
            """["clients","billing"]""", """{"currency":"INR"}""",
            """["clients"]""", """{"currency":"INR","fyStartMonth":4}""");

        Assert.Equal("acme", result.TenantKey);
        Assert.Equal("fmcg-wholesale-distribution", result.TemplateKey);
        Assert.Equal("1.0.0", result.TemplateVersion);
        Assert.Equal("2.0.0", result.TenantConfigurationVersion);
        Assert.Equal("basic", result.PackageKey);
        Assert.False(result.Modules.Matches);
        Assert.False(result.Settings.Matches);
        Assert.Equal(["modules", "settings"], result.Differences);
        Assert.Equal(2, result.Modules.Template.GetArrayLength());
        Assert.Equal(1, result.Modules.Tenant.GetArrayLength());
        Assert.Equal(4, result.Settings.Tenant.GetProperty("fyStartMonth").GetInt32());
        Assert.False(result.Settings.Template.TryGetProperty("fyStartMonth", out _));
    }

    [Fact]
    public void Compare_EqualSourcesHaveNoDifferences()
    {
        var result = Preview();
        Assert.True(result.Modules.Matches);
        Assert.True(result.Settings.Matches);
        Assert.Empty(result.Differences);
    }

    [Fact]
    public void Compare_InvalidJsonFallsBackToEmptySections()
    {
        var result = EffectiveConfigurationService.Compare(
            "acme", "trading", "1.0.0", "1.0.0", "basic",
            "not-json", "not-json", "[]", "{}");

        Assert.True(result.Modules.Matches);
        Assert.True(result.Settings.Matches);
        Assert.Empty(result.Differences);
        Assert.Equal(0, result.Modules.Template.GetArrayLength());
        Assert.Empty(result.Settings.Template.EnumerateObject());
    }

    [Fact]
    public async Task Preview_WithoutPlatformConnection_IsUnavailable()
    {
        var service = Service(new() { ["Tenancy:Key"] = "acme" }, "acme");
        Assert.Null(await service.GetPreviewAsync(default));
    }

    [Fact]
    public async Task Preview_WithoutTenantKey_IsUnavailable()
    {
        var service = Service(new() { ["ConnectionStrings:Platform"] = "PLATFORM_CS" }, null);
        Assert.Null(await service.GetPreviewAsync(default));
    }

    [Fact]
    public async Task Controller_ReturnsPreview_WhenAvailable()
    {
        var controller = new ConfigurationController(new FakeService(Preview()));

        var ok = Assert.IsType<OkObjectResult>(await controller.GetEffective(default));
        var result = Assert.IsType<EffectiveConfigurationPreviewDto>(ok.Value);
        Assert.Equal("acme", result.TenantKey);
        Assert.Empty(result.Differences);
    }

    [Fact]
    public async Task Controller_ReturnsNotFound_WhenUnavailable()
    {
        var controller = new ConfigurationController(new FakeService(null));

        var notFound = Assert.IsType<NotFoundObjectResult>(await controller.GetEffective(default));
        Assert.NotNull(notFound.Value);
    }
}

