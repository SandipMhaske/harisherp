using System.Text.Json;
using HarishERP.Api.Controllers;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class YearEndClosingTests
{
    private static readonly DateOnly CloseDate = new(2026, 3, 31);

    [Fact]
    public void Closing_IncomeAndExpense_PostsProfitToRetainedEarnings()
    {
        var result = JournalPosting.BuildYearEndClosing(new[]
        {
            Entry(("4110", 0, 1000), ("5990", 600, 0))
        }, CloseDate);

        Assert.Equal(2, result.Count);
        Assert.Equal("closing_2026-03-31", result[0].Ref);
        AssertLine(result[0], 0, "4110", 1000, 0);
        AssertLine(result[0], 1, "3300", 0, 1000);
        AssertLine(result[0], 2, "3300", 600, 0);
        AssertLine(result[0], 3, "5990", 0, 600);
        Assert.Equal(1600m, result[0].TotalDebit);
        Assert.Equal(1600m, result[0].TotalCredit);
        Assert.Equal("carryfwd_2026-03-31", result[1].Ref);
        AssertLine(result[1], 0, "3300", 400, 0);
        AssertLine(result[1], 1, "3200", 0, 400);
    }

    [Fact]
    public void Closing_ExpenseOnly_PostsLossFromRetainedEarnings()
    {
        var result = JournalPosting.BuildYearEndClosing(new[]
        {
            Entry(("5400", 500, 0), ("5990", 1000, 0))
        }, CloseDate);

        Assert.Equal(2, result.Count);
        Assert.Equal(1500m, result[0].TotalDebit);
        AssertLine(result[1], 0, "3200", 1500, 0);
        AssertLine(result[1], 1, "3300", 0, 1500);
    }

    [Fact]
    public void Closing_IncomeOnly_CarriesFullProfit()
    {
        var result = JournalPosting.BuildYearEndClosing(new[]
        {
            Entry(("4110", 0, 1000), ("4300", 0, 250))
        }, CloseDate);

        AssertLine(result[0], 0, "4110", 1000, 0);
        AssertLine(result[0], 1, "3300", 0, 1000);
        AssertLine(result[0], 2, "4300", 250, 0);
        AssertLine(result[0], 3, "3300", 0, 250);
        AssertLine(result[1], 0, "3300", 1250, 0);
        AssertLine(result[1], 1, "3200", 0, 1250);
    }

    [Fact]
    public void Closing_ZeroNet_SkipsCarryForward()
    {
        var result = JournalPosting.BuildYearEndClosing(new[]
        {
            Entry(("4110", 0, 100), ("5990", 100, 0))
        }, CloseDate);

        Assert.Single(result);
        Assert.Equal(200m, result[0].TotalDebit);
        Assert.Equal(200m, result[0].TotalCredit);
    }

    [Fact]
    public void Closing_SubCentBalances_ProducesNoEntries()
    {
        var result = JournalPosting.BuildYearEndClosing(new[]
        {
            Entry(("4110", 0, 0.009m), ("5990", 0.009m, 0))
        }, CloseDate);

        Assert.Empty(result);
    }

    [Fact]
    public async Task YearEndClose_NoBalances_ReturnsSuccessWithZeroCount()
    {
        await using var db = NewDb();
        var controller = new JournalController(db);

        var response = await controller.YearEndClose(new YearEndCloseRequest { Date = CloseDate }, default);

        var ok = Assert.IsType<OkObjectResult>(response);
        Assert.Contains("No income or expense balances to close", JsonSerializer.Serialize(ok.Value));
    }

    [Fact]
    public async Task YearEndClose_DuplicateDate_ReturnsBadRequest()
    {
        await using var db = NewDb();
        db.JournalEntries.Add(Entry(("4110", 0, 100)));
        var existing = Entry(("3200", 0, 100));
        existing.Date = CloseDate.ToDateTime(TimeOnly.MinValue);
        existing.Ref = "closing_2026-03-31";
        existing.RefType = "closing";
        db.JournalEntries.Add(existing);
        await db.SaveChangesAsync();
        var controller = new JournalController(db);

        var response = await controller.YearEndClose(new YearEndCloseRequest { Date = CloseDate }, default);

        var bad = Assert.IsType<BadRequestObjectResult>(response);
        Assert.Contains("Closing entry already exists for 2026-03-31", JsonSerializer.Serialize(bad.Value));
        Assert.Equal(2, await db.JournalEntries.CountAsync());
    }

    private static AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"year-end-{Guid.NewGuid()}").Options);

    private static JournalEntry Entry(params (string Account, decimal Debit, decimal Credit)[] lines) => new()
    {
        Date = CloseDate.ToDateTime(TimeOnly.MinValue),
        Ref = "test", RefType = "manual", Narration = "test",
        Lines = lines.Select(l => new JournalLine { Account = l.Account, Debit = l.Debit, Credit = l.Credit }).ToList(),
        TotalDebit = lines.Sum(l => l.Debit),
        TotalCredit = lines.Sum(l => l.Credit)
    };

    private static void AssertLine(JournalEntry entry, int index, string account, decimal debit, decimal credit)
    {
        var line = entry.Lines[index];
        Assert.Equal(account, line.Account);
        Assert.Equal(debit, line.Debit);
        Assert.Equal(credit, line.Credit);
    }
}
