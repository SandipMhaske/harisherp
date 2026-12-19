namespace HarishERP.Infrastructure.Persistence;

public sealed record EntityChange(string Entity, string Action, Guid Id, string? TenantKey = null, string? BranchId = null);

public interface IEntityChangeSink
{
    Task NotifyAsync(IReadOnlyList<EntityChange> changes, CancellationToken cancellationToken = default);
}

public sealed class NullEntityChangeSink : IEntityChangeSink
{
    public Task NotifyAsync(IReadOnlyList<EntityChange> changes, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
