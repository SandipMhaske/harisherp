using HarishERP.Api.Controllers;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HarishERP.Tests;

public sealed class EInvoiceGateTests
{
    private static AppDbContext Db() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"einvoice-{Guid.NewGuid():N}").Options);

    private static IConfiguration Config(bool enabled) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["EInvoice:Enabled"] = enabled.ToString() })
        .Build();

    [Fact]
    public async Task EInvoice_IsDisabledUntilConfigured()
    {
        using var db = Db();
        var result = await new EInvoiceController(db, Config(false)).Generate(Guid.NewGuid(), default);
        Assert.Equal(501, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task EWayBill_IsDisabledUntilConfigured()
    {
        using var db = Db();
        var result = await new EWayBillsController(db, Config(false)).Generate(Guid.NewGuid(), default);
        Assert.Equal(501, Assert.IsType<ObjectResult>(result).StatusCode);
    }
}
