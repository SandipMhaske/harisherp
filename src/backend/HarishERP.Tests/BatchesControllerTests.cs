using HarishERP.Api.Controllers;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class BatchesControllerTests
{
    private static (BatchesController Controller, AppDbContext Db) Setup()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        return (new BatchesController(db), db);
    }

    private static async Task<ProductBatch> Seed(AppDbContext db, decimal availableQty = 10)
    {
        var b = new ProductBatch
        {
            BatchNumber = "B-1", ExpiryDate = new DateTime(2026, 12, 15), Quantity = 10,
            AvailableQty = availableQty, PurchaseRate = 5m
        };
        db.ProductBatches.Add(b);
        await db.SaveChangesAsync();
        return b;
    }

    [Fact]
    public async Task Update_ChangesMutableFields_KeepsProduct()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        var res = await ctrl.Update(b.Id, new UpdateProductBatchRequest(BatchNumber: "B-2", AvailableQty: 4, Blocked: true), default);
        Assert.IsType<OkObjectResult>(res.Result);
        db.ChangeTracker.Clear();
        var saved = await db.ProductBatches.FindAsync(b.Id);
        Assert.Equal("B-2", saved!.BatchNumber);
        Assert.Equal(4m, saved.AvailableQty);
        Assert.True(saved.Blocked);
        Assert.Equal(b.ProductId, saved.ProductId);
    }

    [Fact]
    public async Task Update_RejectsNegativeQuantity_AndPastExpiry()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Update(b.Id, new UpdateProductBatchRequest(Quantity: -1), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Update(b.Id, new UpdateProductBatchRequest(
            ManufacturingDate: new DateTime(2026, 12, 20), ExpiryDate: new DateTime(2026, 12, 15)), default)).Result);
    }

    [Fact]
    public async Task Delete_RefusesNonEmptyBatch_AndRemovesEmptyOne()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        Assert.IsType<ConflictObjectResult>((await ctrl.Delete(b.Id, default)).Result);
        b.AvailableQty = 0;
        await db.SaveChangesAsync();
        Assert.IsType<OkObjectResult>((await ctrl.Delete(b.Id, default)).Result);
        Assert.Empty(await db.ProductBatches.ToListAsync());
    }

    [Fact]
    public async Task Action_TogglesBlockAndQuarantine()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        Assert.IsType<OkObjectResult>((await ctrl.Action(b.Id, new BatchActionRequest("block"), default)).Result);
        Assert.True(b.Blocked);
        await ctrl.Action(b.Id, new BatchActionRequest("quarantine", 1), default);
        Assert.True(b.Quarantined);
        Assert.Equal(10m, b.AvailableQty); // quarantine is a flag, not a stock move (legacy quirk)
        await ctrl.Action(b.Id, new BatchActionRequest("unblock"), default);
        await ctrl.Action(b.Id, new BatchActionRequest("release"), default);
        Assert.False(b.Blocked);
        Assert.False(b.Quarantined);
    }

    [Fact]
    public async Task Action_SizedActionsValidateQty_AndAccumulate()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Action(b.Id, new BatchActionRequest("write-off"), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Action(b.Id, new BatchActionRequest("supplier-return", 11), default)).Result);

        await ctrl.Action(b.Id, new BatchActionRequest("write-off", 3, "Expired"), default);
        await ctrl.Action(b.Id, new BatchActionRequest("supplier-return", 2, "Near expiry"), default);
        Assert.Equal(5m, b.AvailableQty);
        Assert.Equal(3m, b.WrittenOffQty);
        Assert.Equal(2m, b.ReturnedQty);
        Assert.Equal("supplier-return", b.Status);
    }

    [Fact]
    public async Task Action_RejectsUnknownAction_AndMissingBatch()
    {
        var (ctrl, db) = Setup();
        var b = await Seed(db);
        Assert.IsType<BadRequestObjectResult>((await ctrl.Action(b.Id, new BatchActionRequest("nope"), default)).Result);
        Assert.IsType<NotFoundObjectResult>((await ctrl.Action(Guid.NewGuid(), new BatchActionRequest("block"), default)).Result);
    }

}
