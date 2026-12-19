using HarishERP.Api.Authorization;

namespace HarishERP.Tests;

public sealed class R33ScopeTests
{
    [Theory]
    [InlineData("", "clients", false)]
    [InlineData("*", "clients", true)]
    [InlineData("all", "clients", true)]
    [InlineData("clients", "clients", true)]
    [InlineData("clients", "billing", false)]
    [InlineData("module:clients", "clients", true)]
    [InlineData("clients,billing", "billing", true)]
    [InlineData("module:clients module:billing", "billing", true)]
    [InlineData("module:clients", "billing", false)]
    public void ScopeAllows_NarrowOnly(string scope, string module, bool expected) =>
        Assert.Equal(expected, PlatformSupportGrantValidator.ScopeAllows(scope, module));
}
