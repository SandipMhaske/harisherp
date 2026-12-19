using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class HrLifecycleTests
{
    [Fact]
    public async Task Advance_UpdateAndRepayments_TrackOutstandingAndClose()
    {
        await using var db = NewDb();
        var advance = new Advance { Amount = 100m, Date = DateTime.UtcNow.Date, Status = "approved" };
        db.Advances.Add(advance);
        await db.SaveChangesAsync();
        var controller = new AdvancesController(db);

        Assert.IsType<OkObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(Amount: 120m), default));

        Assert.IsType<OkObjectResult>(await controller.Repay(advance.Id, new AdvanceRepaymentRequest(50m, DateTime.UtcNow.Date), default));
        Assert.Equal(70m, advance.Amount - advance.RepaidAmount);
        Assert.Equal("active", advance.Status);

        Assert.IsType<BadRequestObjectResult>(await controller.Repay(advance.Id, new AdvanceRepaymentRequest(80m, DateTime.UtcNow.Date), default));

        Assert.IsType<OkObjectResult>(await controller.Repay(advance.Id, new AdvanceRepaymentRequest(70m, DateTime.UtcNow.Date), default));
        Assert.Equal("closed", advance.Status);
        Assert.Equal(0m, advance.Amount - advance.RepaidAmount);
    }

    [Fact]
    public async Task AttendanceLock_MonthBecomesRange_AndDuplicateIsRejected()
    {
        await using var db = NewDb();
        var controller = new AttendanceLocksController(db);

        var created = await controller.Create(new AttendanceLockRequest(Month: "2026-02"), default);
        Assert.IsType<OkObjectResult>(created);
        var row = await db.AttendanceLocks.SingleAsync();
        Assert.Equal(new DateTime(2026, 2, 1), row.FromDate);
        Assert.Equal(new DateTime(2026, 2, 28), row.ToDate);

        Assert.IsType<BadRequestObjectResult>(await controller.Create(new AttendanceLockRequest(Month: "2026-02"), default));
        Assert.IsType<BadRequestObjectResult>(await controller.Create(new AttendanceLockRequest(Month: "2026-13"), default));

        Assert.IsType<NoContentResult>(await controller.Delete(row.Id, default));
        Assert.Equal(0, await db.AttendanceLocks.CountAsync());
    }

    [Fact]
    public async Task LeaveBalance_Update_RecomputesBalance()
    {
        await using var db = NewDb();
        var balance = new LeaveBalance { OpeningBalance = 10m, Accrued = 2m, Used = 1m, CarryForward = 3m };
        db.LeaveBalances.Add(balance);
        await db.SaveChangesAsync();

        var res = await new LeaveBalancesController(db).Update(balance.Id,
            new UpdateLeaveBalanceRequest(OpeningBalance: 10m, Accrued: 2m, Used: 1m, CarryForward: 3m, Adjusted: 4m), default);

        Assert.IsType<OkObjectResult>(res);
        Assert.Equal(18m, balance.Balance);
    }

    [Fact]
    public async Task PayrollPeriod_UpdateAndDelete()
    {
        await using var db = NewDb();
        var period = new PayrollPeriod { Year = 2026, Month = 2, Status = "open" };
        db.PayrollPeriods.Add(period);
        await db.SaveChangesAsync();
        var controller = new PayrollPeriodsController(db);

        Assert.IsType<OkObjectResult>(await controller.Update(period.Id,
            new UpdatePayrollPeriodRequest(Status: "closed", StartDate: new DateTime(2026, 2, 1), EndDate: new DateTime(2026, 2, 28)), default));
        Assert.Equal("closed", period.Status);
        Assert.Equal(new DateTime(2026, 2, 1), period.StartDate);

        Assert.IsType<NoContentResult>(await controller.Delete(period.Id, default));
        Assert.Equal(0, await db.PayrollPeriods.CountAsync());
    }

    [Fact]
    public async Task PayrollRun_Delete_BlocksFinalizedOnly()
    {
        await using var db = NewDb();
        var draft = new PayrollRun { Status = "draft" };
        var finalized = new PayrollRun { Status = "finalized" };
        db.PayrollRuns.AddRange(draft, finalized);
        await db.SaveChangesAsync();
        var controller = new PayrollRunsController(db);

        Assert.IsType<BadRequestObjectResult>(await controller.Delete(finalized.Id, default));
        Assert.IsType<NoContentResult>(await controller.Delete(draft.Id, default));
        Assert.Equal(1, await db.PayrollRuns.CountAsync());
    }

    [Fact]
    public async Task Advance_CreateAndUpdate_RejectInvalidAmountsAndClientControlledFields()
    {
        await using var db = NewDb();
        var employeeId = Guid.NewGuid();
        db.Employees.Add(new Employee { Id = employeeId, Name = "Asha" });
        await db.SaveChangesAsync();
        var controller = new AdvancesController(db);

        Assert.IsType<BadRequestObjectResult>((await controller.Create(new Advance { EmployeeId = employeeId, Amount = 0 }, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new Advance { EmployeeId = Guid.Empty, Amount = 100 }, default)).Result);

        var created = await controller.Create(new Advance
        {
            Id = Guid.NewGuid(), EmployeeId = employeeId, Amount = 100, Status = "bogus", RepaidAmount = 100
        }, default);
        var advance = Assert.IsType<OkObjectResult>(created.Result).Value as Advance;
        Assert.NotNull(advance);
        Assert.NotEqual(Guid.Empty, advance!.Id);
        Assert.Equal("pending", advance.Status);
        Assert.Equal(0m, advance.RepaidAmount);

        Assert.IsType<BadRequestObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(Amount: -5m), default));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(RepaidAmount: 150m), default));
        Assert.IsType<OkObjectResult>(await controller.Update(advance.Id, new UpdateAdvanceRequest(Amount: 150m, RepaidAmount: 50m), default));
    }

    [Fact]
    public async Task ReturnOrder_Update_ReplacesItemsAndRecalculatesTotal()
    {
        await using var db = NewDb();
        var order = new ReturnOrder
        {
            ReturnNumber = "RET-1", ReturnDate = DateTime.UtcNow.Date,
            Items = { new ReturnOrderItem { ProductNameSnapshot = "Old", Quantity = 1m, Rate = 10m, LineTotal = 10m } },
            Total = 10m
        };
        db.ReturnOrders.Add(order);
        await db.SaveChangesAsync();

        var res = await new ReturnOrdersController(db).Update(order.Id, new HarishERP.Application.DTOs.CreateReturnOrderRequest(
            Reason: "damaged",
            Items:
            [
                new HarishERP.Application.DTOs.CreateReturnOrderItemRequest(ProductName: "A", Quantity: 2m, Rate: 10m),
                new HarishERP.Application.DTOs.CreateReturnOrderItemRequest(ProductName: "B", Quantity: 3m, Rate: 10m)
            ]), default);

        Assert.IsType<OkObjectResult>(res.Result);
        Assert.Equal("damaged", order.Reason);
        Assert.Equal(50m, order.Total);
        Assert.Equal(2, order.Items.Count);
        Assert.Equal(2, await db.ReturnOrderItems.CountAsync());
    }

    [Fact]
    public async Task ReturnOrder_CreateAndUpdate_RejectNonPositiveItems()
    {
        await using var db = NewDb();
        var controller = new ReturnOrdersController(db);

        var badCreate = await controller.Create(new HarishERP.Application.DTOs.CreateReturnOrderRequest(
            Items: [new HarishERP.Application.DTOs.CreateReturnOrderItemRequest(ProductName: "A", Quantity: 0, Rate: 10)]), default);
        Assert.IsType<BadRequestObjectResult>(badCreate.Result);
        Assert.Equal(0, await db.ReturnOrders.CountAsync());

        var order = new ReturnOrder
        {
            ReturnNumber = "RET-VALID", ReturnDate = DateTime.UtcNow.Date,
            Items = { new ReturnOrderItem { ProductNameSnapshot = "Old", Quantity = 1m, Rate = 10m, LineTotal = 10m } },
            Total = 10m
        };
        db.ReturnOrders.Add(order);
        await db.SaveChangesAsync();

        var badUpdate = await controller.Update(order.Id, new HarishERP.Application.DTOs.CreateReturnOrderRequest(
            Reason: "bogus",
            Items: [new HarishERP.Application.DTOs.CreateReturnOrderItemRequest(ProductName: "Bad", Quantity: 2m, Rate: -1m)]), default);
        Assert.IsType<BadRequestObjectResult>(badUpdate.Result);
        Assert.Equal(10m, order.Total);
        Assert.Equal("Old", Assert.Single(order.Items).ProductNameSnapshot);
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"hr-lifecycle-{Guid.NewGuid():N}").Options);
}
