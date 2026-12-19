using HarishERP.Api;
using HarishERP.Domain.Entities;

namespace HarishERP.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Domain_DoesNotReferenceInfrastructureOrHttp()
    {
        var names = typeof(Invoice).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet();
        Assert.DoesNotContain("HarishERP.Infrastructure", names);
        Assert.DoesNotContain("HarishERP.Api", names);
        Assert.DoesNotContain("Microsoft.AspNetCore.Mvc.Core", names);
    }

    [Fact]
    public void Application_DoesNotReferenceInfrastructureOrHttp()
    {
        var names = typeof(HarishERP.Application.Common.PagedResult<object>).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet();
        Assert.DoesNotContain("HarishERP.Infrastructure", names);
        Assert.DoesNotContain("HarishERP.Api", names);
    }

    [Fact]
    public void Infrastructure_DoesNotReferenceApi()
    {
        var names = typeof(HarishERP.Infrastructure.Persistence.AppDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet();
        Assert.DoesNotContain("HarishERP.Api", names);
    }

    [Fact]
    public void Api_DoesNotReferencePlatformAssemblies()
    {
        var names = typeof(Program).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet();
        Assert.DoesNotContain("HarishERP.Platform.Infrastructure", names);
        Assert.DoesNotContain("HarishERP.Platform.Domain", names);
    }
}
