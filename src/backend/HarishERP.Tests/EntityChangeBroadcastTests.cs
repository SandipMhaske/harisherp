using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class EntityChangeBroadcastTests
{
    [Fact]
    public async Task SaveChanges_ReportsAggregateChanges_ButSkipsJournalLines()
    {
        var sink = new RecordingSink();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"broadcast-{Guid.NewGuid()}")
            .Options;
        await using var db = new AppDbContext(options, sink);

        var client = new Client { Name = "Acme" };
        db.Clients.Add(client);
        db.JournalEntries.Add(new JournalEntry
        {
            Date = DateTime.UtcNow.Date,
            Ref = "test",
            RefType = "manual",
            Lines = new List<JournalLine> { new() { Account = "1110", Debit = 1m } }
        });
        await db.SaveChangesAsync();

        Assert.Equal(2, sink.Changes.Count);
        Assert.Contains(sink.Changes, c => c.Entity == "Client" && c.Action == "created" && c.Id == client.Id);
        Assert.Contains(sink.Changes, c => c.Entity == "JournalEntry" && c.Action == "created");
        Assert.DoesNotContain(sink.Changes, c => c.Entity == "JournalLine");

        client.Name = "Acme Ltd";
        await db.SaveChangesAsync();
        Assert.Contains(sink.Changes, c => c.Entity == "Client" && c.Action == "updated" && c.Id == client.Id);

        db.Clients.Remove(client);
        await db.SaveChangesAsync();
        Assert.Contains(sink.Changes, c => c.Entity == "Client" && c.Action == "deleted" && c.Id == client.Id);
    }

    private sealed class RecordingSink : IEntityChangeSink
    {
        public List<EntityChange> Changes { get; } = new();
        public Task NotifyAsync(IReadOnlyList<EntityChange> changes, CancellationToken cancellationToken = default)
        {
            Changes.AddRange(changes);
            return Task.CompletedTask;
        }
    }
}
