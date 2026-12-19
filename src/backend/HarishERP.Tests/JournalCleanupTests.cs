using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class JournalCleanupTests
{
    [Fact]
    public async Task ExpenseDelete_RemovesItsJournalEntry()
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"journal-cleanup-{Guid.NewGuid():N}").Options);
        var expense = new Expense { Date = DateTime.UtcNow.Date, Description = "Tea", Category = "Office", Amount = 100m };
        db.Expenses.Add(expense);
        db.JournalEntries.Add(new JournalEntry
        {
            Date = expense.Date, Ref = expense.Id.ToString(), RefType = "expense",
            Lines = { new JournalLine { Account = "5300", Debit = 100m }, new JournalLine { Account = "1110", Credit = 100m } }
        });
        await db.SaveChangesAsync();

        var result = await new ExpensesController(db, null!, null!).Delete(expense.Id, default);

        Assert.IsType<NoContentResult>(result);
        Assert.Empty(await db.Expenses.ToListAsync());
        Assert.Empty(await db.JournalEntries.ToListAsync());
    }
}
