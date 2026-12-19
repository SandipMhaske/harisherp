using HarishERP.Api.Controllers;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class PurchaseOrderValidationTests
{
    [Fact]
    public async Task Create_rejects_negative_or_zero_items_before_persisting()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"po-validation-{Guid.NewGuid():N}").Options);
        var controller = new PurchaseOrdersController(db);

        var badQty = await controller.Create(new CreatePurchaseOrderRequest(
            Items: [new CreatePurchaseOrderItemRequest(Name: "A", Quantity: 0, Rate: 10)]), default);
        Assert.IsType<BadRequestObjectResult>(badQty);

        var badRate = await controller.Create(new CreatePurchaseOrderRequest(
            Items: [new CreatePurchaseOrderItemRequest(Name: "A", Quantity: 1, Rate: -5)]), default);
        Assert.IsType<BadRequestObjectResult>(badRate);
        Assert.Empty(db.PurchaseOrders);

        var valid = await controller.Create(new CreatePurchaseOrderRequest(
            Items: [new CreatePurchaseOrderItemRequest(Name: "A", Quantity: 2, Rate: 10, TaxPercent: 18)]), default);
        Assert.IsType<OkObjectResult>(valid);
        var order = Assert.Single(db.PurchaseOrders);
        Assert.Equal(2m, order.Items.Single().Quantity);
    }
}
