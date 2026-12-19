using HarishERP.Api.Controllers;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

/// <summary>
/// Focused contracts for the godown/stock-move endpoints. These existed in the
/// tree without direct tests; the validation here mirrors the legacy
/// `stock-moves` route (product required, transfer|adjustment, qty > 0).
/// </summary>
public class GodownStockMoveTests
{
    private static AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Godown_CreateListDelete_RoundTrips()
    {
        var db = NewDb();
        var ctrl = new GodownsController(db);

        Assert.IsType<BadRequestResult>((await ctrl.Create(new Godown { Name = "  " }, default)).Result);

        await ctrl.Create(new Godown { Name = "B" }, default);
        await ctrl.Create(new Godown { Name = "A" }, default);
        var list = Assert.IsType<OkObjectResult>((await ctrl.List(null, default)).Result);
        var rows = Assert.IsAssignableFrom<List<Godown>>(list.Value);
        Assert.Equal(new[] { "A", "B" }, rows.Select(r => r.Name).ToArray());

        var target = rows[0];
        Assert.IsType<NoContentResult>(await ctrl.Delete(target.Id, default));
        Assert.IsType<NotFoundResult>(await ctrl.Delete(target.Id, default));
        Assert.Single(db.Godowns);
    }

    [Fact]
    public async Task GodownStock_UpsertCreatesThenUpdatesWithoutDuplicate()
    {
        var db = NewDb();
        var ctrl = new GodownStocksController(db);
        var godownId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        var created = await ctrl.Upsert(
            new GodownStock { GodownId = godownId, ProductId = productId, Quantity = 5 }, default);
        Assert.IsType<OkObjectResult>(created.Result);

        var updated = await ctrl.Upsert(
            new GodownStock { GodownId = godownId, ProductId = productId, Quantity = 8 }, default);
        Assert.IsType<OkObjectResult>(updated.Result);

        db.ChangeTracker.Clear();
        var saved = await db.GodownStocks.SingleAsync();
        Assert.Equal(8m, saved.Quantity);
        Assert.Equal(godownId, saved.GodownId);
        Assert.Equal(productId, saved.ProductId);

        Assert.IsType<BadRequestObjectResult>((await ctrl.Upsert(
            new GodownStock { GodownId = Guid.Empty, ProductId = productId, Quantity = 1 }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Upsert(
            new GodownStock { GodownId = godownId, ProductId = productId, Quantity = -1 }, default)).Result);
    }

    [Fact]
    public async Task GodownStock_ListFiltersByGodownAndProduct()
    {
        var db = NewDb();
        var g1 = Guid.NewGuid();
        var g2 = Guid.NewGuid();
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        db.GodownStocks.AddRange(
            new GodownStock { GodownId = g1, ProductId = p1, Quantity = 1 },
            new GodownStock { GodownId = g1, ProductId = p2, Quantity = 2 },
            new GodownStock { GodownId = g2, ProductId = p1, Quantity = 3 },
            new GodownStock { GodownId = g2, ProductId = p2, Quantity = 4 });
        await db.SaveChangesAsync();
        var ctrl = new GodownStocksController(db);

        var byGodown = Assert.IsType<OkObjectResult>((await ctrl.List(g1, null, null, default)).Result);
        var godownRows = Assert.IsAssignableFrom<List<GodownStock>>(byGodown.Value);
        Assert.Equal(2, godownRows.Count);
        Assert.All(godownRows, r => Assert.Equal(g1, r.GodownId));

        var byProduct = Assert.IsType<OkObjectResult>((await ctrl.List(null, p2, null, default)).Result);
        Assert.Equal(2, Assert.IsAssignableFrom<List<GodownStock>>(byProduct.Value).Count);

        var both = Assert.IsType<OkObjectResult>((await ctrl.List(g1, p2, null, default)).Result);
        Assert.Single(Assert.IsAssignableFrom<List<GodownStock>>(both.Value));
    }

    [Fact]
    public async Task StockMove_CreateValidatesAndDefaults()
    {
        var db = NewDb();
        var ctrl = new StockMovesController(db);
        var productId = Guid.NewGuid();

        Assert.IsType<BadRequestObjectResult>((await ctrl.Create(
            new CreateStockMoveRequest(Guid.Empty, Qty: 1), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Create(
            new CreateStockMoveRequest(productId, Type: "theft", Qty: 1), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Create(
            new CreateStockMoveRequest(productId), default)).Result);

        var created = await ctrl.Create(
            new CreateStockMoveRequest(productId, Delta: -3, Reason: "Damage"), default);
        var ok = Assert.IsType<OkObjectResult>(created.Result);
        var dto = Assert.IsType<StockMoveDto>(ok.Value);
        Assert.Equal("adjustment", dto.Type);
        Assert.Equal(-3m, dto.Delta);
        Assert.Equal(3m, dto.Qty); // signed delta becomes a positive magnitude
        Assert.Equal(DateTime.UtcNow.Date, dto.Date);
    }

    [Fact]
    public async Task StockMove_TransferKeepsExplicitValues_ListReturnsNewestFirst()
    {
        var db = NewDb();
        var ctrl = new StockMovesController(db);
        var productId = Guid.NewGuid();
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();

        var transfer = await ctrl.Create(new CreateStockMoveRequest(
            productId, Type: "transfer", FromGodown: from, ToGodown: to,
            Qty: 4, Note: "A to B", Date: new DateTime(2026, 1, 2)), default);
        var dto = Assert.IsType<StockMoveDto>(
            Assert.IsType<OkObjectResult>(transfer.Result).Value);
        Assert.Equal("transfer", dto.Type);
        Assert.Equal(0m, dto.Delta);
        Assert.Equal(4m, dto.Qty);
        Assert.Equal(from, dto.FromGodown);
        Assert.Equal(to, dto.ToGodown);
        Assert.Equal(new DateTime(2026, 1, 2), dto.Date);

        await ctrl.Create(new CreateStockMoveRequest(
            productId, Qty: 1, Date: new DateTime(2026, 1, 3)), default);
        var list = Assert.IsType<OkObjectResult>((await ctrl.List(null, default)).Result);
        var rows = Assert.IsAssignableFrom<List<StockMoveDto>>(list.Value);
        Assert.Equal(new DateTime(2026, 1, 3), rows[0].Date);
        Assert.Equal(new DateTime(2026, 1, 2), rows[1].Date);
    }
}
