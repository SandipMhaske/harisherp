using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class HrValidationTests
{
    [Fact]
    public async Task LeaveBalance_CreateAndUpdate_RejectInvalidValues()
    {
        await using var db = NewDb();
        var controller = new LeaveBalancesController(db);
        var employeeId = Guid.NewGuid();
        var leaveTypeId = Guid.NewGuid();

        Assert.IsType<BadRequestObjectResult>((await controller.Create(new LeaveBalance(), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new LeaveBalance { EmployeeId = employeeId, LeaveTypeId = leaveTypeId, Year = 2026, Used = -1 }, default)).Result);

        var clientId = Guid.NewGuid();
        var created = await controller.Create(new LeaveBalance
        {
            Id = clientId, EmployeeId = employeeId, LeaveTypeId = leaveTypeId, Year = 2026,
            OpeningBalance = 10, Accrued = 2, CarryForward = 1, Used = 3, Adjusted = 0, Balance = 999
        }, default);
        var row = Assert.IsType<OkObjectResult>(created.Result).Value as LeaveBalance;
        Assert.NotNull(row);
        Assert.NotEqual(clientId, row!.Id);
        Assert.Equal(10m, row.Balance);
        Assert.Equal(1, await db.LeaveBalances.CountAsync());

        Assert.IsType<BadRequestObjectResult>(await controller.Update(row.Id, new UpdateLeaveBalanceRequest(Used: -1m), default));
        Assert.Equal(3m, (await db.LeaveBalances.SingleAsync()).Used);
        Assert.IsType<OkObjectResult>(await controller.Update(row.Id, new UpdateLeaveBalanceRequest(Used: 4m), default));
        Assert.Equal(9m, (await db.LeaveBalances.SingleAsync()).Balance);
    }

    [Fact]
    public async Task LeaveRequest_Create_ForcesPendingAndRejectsInvalidInput()
    {
        await using var db = NewDb();
        var controller = new LeaveRequestsController(db);
        var employeeId = Guid.NewGuid();
        var leaveTypeId = Guid.NewGuid();
        var today = DateTime.UtcNow.Date;

        Assert.IsType<BadRequestObjectResult>((await controller.Create(new LeaveRequest(), default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new LeaveRequest
        {
            EmployeeId = employeeId, LeaveTypeId = leaveTypeId, FromDate = today.AddDays(1), ToDate = today
        }, default)).Result);

        var res = await controller.Create(new LeaveRequest
        {
            Id = Guid.NewGuid(), EmployeeId = employeeId, LeaveTypeId = leaveTypeId,
            FromDate = today, ToDate = today.AddDays(1), Status = "approved", Reason = "sick"
        }, default);
        var row = Assert.IsType<OkObjectResult>(res.Result).Value as LeaveRequest;
        Assert.NotNull(row);
        Assert.Equal("pending", row!.Status);
        Assert.Equal(today, row.FromDate);

        Assert.IsType<BadRequestObjectResult>(await controller.Update(row.Id, new LeaveRequest { Status = "hacked" }, default));
        Assert.Equal("pending", (await db.LeaveRequests.SingleAsync()).Status);
        Assert.IsType<OkObjectResult>(await controller.Update(row.Id, new LeaveRequest { Status = "approved" }, default));
        Assert.Equal("approved", (await db.LeaveRequests.SingleAsync()).Status);
    }

    [Fact]
    public async Task Holiday_Create_RejectsBlankNameAndIgnoresClientId()
    {
        await using var db = NewDb();
        var controller = new HolidaysController(db);
        Assert.IsType<BadRequestObjectResult>((await controller.Create(new Holiday { Name = " " }, default)).Result);

        var clientId = Guid.NewGuid();
        var date = new DateTime(2026, 1, 26);
        var res = await controller.Create(new Holiday { Id = clientId, Name = " Republic Day ", Date = date.AddHours(5) }, default);
        var row = Assert.IsType<OkObjectResult>(res.Result).Value as Holiday;
        Assert.NotNull(row);
        Assert.NotEqual(clientId, row!.Id);
        Assert.Equal("Republic Day", row.Name);
        Assert.Equal(date, row.Date);
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"hr-validation-{Guid.NewGuid():N}").Options);
}
