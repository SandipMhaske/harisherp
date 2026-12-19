using System.Security.Claims;
using HarishERP.Api.Controllers;
using HarishERP.Api.Hubs;
using HarishERP.Application.DTOs;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class ReceiptCommandTests
{
    [Fact]
    public async Task Create_ReplaysSavedReceiptForSameKey()
    {
        var (db, controller) = NewController();

        var first = await controller.Create(NewRequest(), default);
        var second = await controller.Create(NewRequest(), default);

        var a = Assert.IsType<CreatedAtActionResult>(first.Result);
        var b = Assert.IsType<CreatedAtActionResult>(second.Result);
        Assert.Equal(((ReceiptDto)a.Value!).Id, ((ReceiptDto)b.Value!).Id);
        Assert.Equal(1, await db.Receipts.CountAsync());
        Assert.Equal(1, await db.JournalEntries.CountAsync());
        Assert.Equal(1, await db.ReceiptCommands.CountAsync());
        Assert.DoesNotContain("key-1", (await db.ReceiptCommands.SingleAsync()).KeyHash);
    }

    [Fact]
    public async Task Create_WithDifferentKey_CreatesAnotherReceipt()
    {
        var (db, controller) = NewController(key: "key-1");

        await controller.Create(NewRequest(), default);
        controller.Request.Headers["Idempotency-Key"] = "key-2";
        await controller.Create(NewRequest(), default);

        Assert.Equal(2, await db.Receipts.CountAsync());
        Assert.Equal(2, await db.JournalEntries.CountAsync());
        Assert.Equal(2, await db.ReceiptCommands.CountAsync());
    }

    [Fact]
    public async Task Create_KeysAreScopedToTenantAndUser()
    {
        await using var db = NewDb();

        await Controller(db, "tenant-a", "user-1", "same-key").Create(NewRequest(), default);
        await Controller(db, "tenant-a", "user-2", "same-key").Create(NewRequest(), default);
        await Controller(db, "tenant-b", "user-1", "same-key").Create(NewRequest(), default);

        Assert.Equal(3, await db.Receipts.CountAsync());
    }

    [Fact]
    public async Task Create_RequiresIdempotencyKey()
    {
        var (_, controller) = NewController(key: null);

        var response = await controller.Create(NewRequest(), default);

        Assert.IsType<BadRequestObjectResult>(response.Result);
    }

    [Theory]
    [InlineData("", 100d)]
    [InlineData("Acme", 0d)]
    public async Task Create_RejectsInvalidRequest(string clientName, double amount)
    {
        var (db, controller) = NewController();

        var response = await controller.Create(NewRequest(clientName, (decimal)amount), default);

        Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.Empty(await db.Receipts.ToListAsync());
        Assert.Empty(await db.ReceiptCommands.ToListAsync());
    }

    private static CreateReceiptRequest NewRequest(string clientName = "Acme", decimal amount = 100m) =>
        new() { ClientName = clientName, Amount = amount, PaymentMode = "cash" };

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"receipt-command-{Guid.NewGuid():N}").Options);

    private static (AppDbContext, ReceiptsController) NewController(
        string tenant = "tenant-a", string user = "user-1", string? key = "key-1")
    {
        var db = NewDb();
        return (db, Controller(db, tenant, user, key));
    }

    private static ReceiptsController Controller(AppDbContext db, string tenant, string user, string? key)
    {
        var controller = new ReceiptsController(db, new FakeHub(), new FakeTenant(tenant));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, user) }, "test"))
            }
        };
        if (key is not null) controller.Request.Headers["Idempotency-Key"] = key;
        return controller;
    }

    private sealed class FakeTenant(string? key) : ITenantContext
    {
        public string? TenantKey => key; public string? BranchId => null;
    }

    private sealed class FakeHub : IHubContext<ErpHub>
    {
        public IHubClients Clients { get; } = new FakeClients();
        public IGroupManager Groups { get; } = new FakeGroups();

        private sealed class FakeClients : IHubClients
        {
            private readonly IClientProxy _proxy = new FakeProxy();
            public IClientProxy All => _proxy;
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => _proxy;
            public IClientProxy Client(string connectionId) => _proxy;
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => _proxy;
            public IClientProxy Group(string groupName) => _proxy;
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => _proxy;
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => _proxy;
            public IClientProxy User(string userId) => _proxy;
            public IClientProxy Users(IReadOnlyList<string> userIds) => _proxy;
        }

        private sealed class FakeProxy : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[]? args, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
        }

        private sealed class FakeGroups : IGroupManager
        {
            public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
            public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
        }
    }
}

