using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class SalesmanConfigTests
{
    private static string Hash(string pin) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pin))).ToLowerInvariant();
    private static JsonElement Body(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static bool IsValid(IActionResult result)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        return doc.RootElement.GetProperty("valid").GetBoolean();
    }

    private static string? ErrorCode(IActionResult result)
    {
        var json = result switch
        {
            BadRequestObjectResult b => JsonSerializer.Serialize(b.Value),
            UnauthorizedObjectResult u => JsonSerializer.Serialize(u.Value),
            ObjectResult o => JsonSerializer.Serialize(o.Value),
            _ => "{}"
        };
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    private static (SalesmanController Controller, AppDbContext Db) Create(string? value = null, string ip = "10.1.0.1")
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"salesman-config-{Guid.NewGuid()}").Options);
        if (value is not null)
        {
            db.ApplicationSettings.Add(new ApplicationSetting { Key = "salesman_config", Value = value });
            db.SaveChanges();
        }
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        var controller = new SalesmanController(db) { ControllerContext = new ControllerContext { HttpContext = context } };
        return (controller, db);
    }

    [Fact]
    public async Task Get_NormalizesConfig_WithoutExposingHash()
    {
        var (controller, _) = Create($"{{\"lanEnabled\":true,\"pinHash\":\"{Hash("1234")}\",\"businessName\":\"Harish\",\"extra\":\"keep\"}}");

        var ok = Assert.IsType<OkObjectResult>(await controller.Get(default));
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        var root = doc.RootElement;
        Assert.True(root.GetProperty("lanEnabled").GetBoolean());
        Assert.True(root.GetProperty("pinSet").GetBoolean());
        Assert.True(root.GetProperty("hasPin").GetBoolean());
        Assert.Equal("Harish", root.GetProperty("businessName").GetString());
        Assert.Equal("keep", root.GetProperty("extra").GetString());
        Assert.False(root.TryGetProperty("pinHash", out _));
    }

    [Fact]
    public async Task Get_NoConfig_ReturnsDefaults()
    {
        var (controller, _) = Create();

        var ok = Assert.IsType<OkObjectResult>(await controller.Get(default));
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        Assert.False(doc.RootElement.GetProperty("lanEnabled").GetBoolean());
        Assert.False(doc.RootElement.GetProperty("pinSet").GetBoolean());
        Assert.False(doc.RootElement.GetProperty("hasPin").GetBoolean());
        Assert.Equal("", doc.RootElement.GetProperty("businessName").GetString());
    }

    [Fact]
    public async Task Save_ValidatesPinDigits()
    {
        var (controller, db) = Create();

        Assert.Equal("invalid-pin", ErrorCode(await controller.Save(Body("{\"pin\":\"12ab\"}"), default)));
        Assert.Equal("invalid-pin", ErrorCode(await controller.Save(Body("{\"pin\":\"12345678901\"}"), default)));
        Assert.Empty(db.ApplicationSettings);
    }

    [Fact]
    public async Task Save_RequiresMatchingCurrentPin_WhenPinExists()
    {
        var seed = $"{{\"pinHash\":\"{Hash("1234")}\",\"lanEnabled\":false}}";
        var (controller, db) = Create(seed, "10.1.0.2");

        Assert.Equal("current-pin-required", ErrorCode(await controller.Save(Body("{\"lanEnabled\":true}"), default)));
        Assert.Equal("current-pin-required", ErrorCode(await controller.Save(Body("{\"currentPin\":\"0000\",\"lanEnabled\":true}"), default)));
        Assert.Equal(seed, (await db.ApplicationSettings.SingleAsync()).Value);
    }

    [Fact]
    public async Task Save_WithCurrentPin_StoresHashAndSettings()
    {
        var (controller, db) = Create($"{{\"pinHash\":\"{Hash("1234")}\"}}", "10.1.0.3");

        Assert.IsType<OkObjectResult>(await controller.Save(
            Body("{\"currentPin\":\"1234\",\"pin\":\"5678\",\"lanEnabled\":true,\"businessName\":\"Shop\"}"), default));

        var stored = (await db.ApplicationSettings.SingleAsync()).Value;
        using var doc = JsonDocument.Parse(stored);
        Assert.Equal(Hash("5678"), doc.RootElement.GetProperty("pinHash").GetString());
        Assert.True(doc.RootElement.GetProperty("lanEnabled").GetBoolean());
        Assert.Equal("Shop", doc.RootElement.GetProperty("businessName").GetString());
        Assert.DoesNotContain("5678", stored);
        Assert.False(doc.RootElement.TryGetProperty("currentPin", out _));
    }

    [Fact]
    public async Task Save_EmptyPin_RemovesPin()
    {
        var (controller, db) = Create($"{{\"pinHash\":\"{Hash("1234")}\"}}", "10.1.0.4");

        Assert.IsType<OkObjectResult>(await controller.Save(Body("{\"currentPin\":\"1234\",\"pin\":\"\"}"), default));

        using var doc = JsonDocument.Parse((await db.ApplicationSettings.SingleAsync()).Value);
        Assert.Equal("", doc.RootElement.GetProperty("pinHash").GetString());
        Assert.True(IsValid(await controller.Verify(new PinRequest("1234"), default)));
    }

    [Fact]
    public async Task Verify_NoPin_ReturnsValid()
    {
        var (controller, _) = Create(ip: "10.1.0.5");

        Assert.True(IsValid(await controller.Verify(new PinRequest("9999"), default)));
    }

    [Fact]
    public async Task Verify_WrongPinInvalid_CorrectPinValid()
    {
        var (controller, _) = Create($"{{\"pinHash\":\"{Hash("1234")}\"}}", "10.1.0.6");

        Assert.False(IsValid(await controller.Verify(new PinRequest("0000"), default)));
        Assert.True(IsValid(await controller.Verify(new PinRequest("1234"), default)));
    }

    [Fact]
    public async Task Verify_FiveFailuresLockOut_AndSuccessResetsCounter()
    {
        var (controller, _) = Create($"{{\"pinHash\":\"{Hash("1234")}\"}}", "10.1.0.7");

        for (var i = 0; i < 4; i++) Assert.False(IsValid(await controller.Verify(new PinRequest("0000"), default)));
        Assert.True(IsValid(await controller.Verify(new PinRequest("1234"), default)));
        for (var i = 0; i < 5; i++) Assert.False(IsValid(await controller.Verify(new PinRequest("0000"), default)));

        var locked = Assert.IsType<ObjectResult>(await controller.Verify(new PinRequest("1234"), default));
        Assert.Equal(429, locked.StatusCode);
        Assert.Equal("rate-limited", ErrorCode(locked));
        Assert.True(controller.Response.Headers.ContainsKey("Retry-After"));
    }
}
