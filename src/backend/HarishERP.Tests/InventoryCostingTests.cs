using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class InventoryCostingTests
{
    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"inventory-costing-{Guid.NewGuid():N}").Options);

    [Fact]
    public async Task Fifo_ConsumesOldestLayersFirst_AndRevaluesAverage()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 10, AverageCost = 15, ValuationMethod = "fifo" };
        db.Products.Add(product);
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = product.Id, QtyReceived = 5, QtyRemaining = 5, UnitCost = 10, ReceivedOn = new DateTime(2026, 1, 1) });
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = product.Id, QtyReceived = 5, QtyRemaining = 5, UnitCost = 20, ReceivedOn = new DateTime(2026, 2, 1) });
        await db.SaveChangesAsync();

        var result = await InventoryCosting.ConsumeAsync(db, product, 7);

        Assert.Equal(90m, result.TotalCost); // 5 * 10 + 2 * 20
        Assert.Equal(12.8571m, result.UnitCost);
        Assert.Equal(3m, (await db.InventoryCostLayers.SingleAsync(l => l.UnitCost == 20)).QtyRemaining);
        Assert.Equal(20m, product.AverageCost); // only the 20-cost layer remains
    }

    [Fact]
    public async Task WeightedAverage_UsesBookRate_WhileStillDrainingLayers()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 10, AverageCost = 12, ValuationMethod = "weighted-avg" };
        db.Products.Add(product);
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = product.Id, QtyReceived = 5, QtyRemaining = 5, UnitCost = 10, ReceivedOn = new DateTime(2026, 1, 1) });
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = product.Id, QtyReceived = 5, QtyRemaining = 5, UnitCost = 20, ReceivedOn = new DateTime(2026, 2, 1) });
        await db.SaveChangesAsync();

        var result = await InventoryCosting.ConsumeAsync(db, product, 10);

        Assert.Equal(120m, result.TotalCost);
        Assert.Equal(12m, product.AverageCost);
        Assert.Equal(0m, db.InventoryCostLayers.Local.Sum(l => l.QtyRemaining));
    }

    [Fact]
    public async Task MissingLayers_FallBackToAverageCost_NotFree()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 2, AverageCost = 25, ValuationMethod = "fifo" };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var result = await InventoryCosting.ConsumeAsync(db, product, 2);

        Assert.Equal(50m, result.TotalCost);
    }
}
