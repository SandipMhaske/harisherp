namespace HarishERP.Domain.Services;

/// <summary>
/// Port of legacy `src/utils.js` `allocateFEFO` / `validateBatchAllocations`.
/// Earliest-expiry saleable batch first; expired, blocked, quarantined and empty batches never allocate.
/// Near-expiry batches stay allocatable — warnings, not exclusion, govern them.
/// </summary>
public static class FefoAllocator
{
    public record BatchInput(Guid Id, string BatchNumber, DateTime? ExpiryDate, decimal AvailableQty, bool Blocked, bool Quarantined);
    public record Allocation(Guid BatchId, string BatchNumber, decimal Qty, DateTime? ExpiryDate);
    public record Result(IReadOnlyList<Allocation> Allocations, decimal Shortfall);

    public static Result Allocate(IEnumerable<BatchInput> batches, decimal quantity, DateTime? today = null)
    {
        var todayDate = (today ?? DateTime.UtcNow.Date).Date;
        var need = Math.Max(0m, quantity);
        var allocations = new List<Allocation>();
        var pool = (batches ?? Enumerable.Empty<BatchInput>())
            .Where(b => b.AvailableQty > 0 && !b.Blocked && !b.Quarantined)
            .Where(b => !b.ExpiryDate.HasValue || b.ExpiryDate.Value.Date >= todayDate)
            .OrderBy(b => b.ExpiryDate ?? DateTime.MaxValue)
            .ThenBy(b => b.BatchNumber, StringComparer.OrdinalIgnoreCase);

        foreach (var b in pool)
        {
            if (need <= 0.0001m) break;
            var take = Math.Min(b.AvailableQty, need);
            if (take > 0)
            {
                allocations.Add(new Allocation(b.Id, b.BatchNumber, Math.Round(take, 3), b.ExpiryDate));
                need -= take;
            }
        }
        return new Result(allocations, Math.Round(Math.Max(0m, need), 3));
    }

    /// <summary>Re-derives everything from current batches; never trusts client-sent status/quantities.</summary>
    public static List<string> Validate(IEnumerable<Allocation> allocations, IEnumerable<BatchInput> batches,
        int minShelfDays = 0, bool blockExpired = true, DateTime? today = null)
    {
        var todayDate = (today ?? DateTime.UtcNow.Date).Date;
        var byId = (batches ?? Enumerable.Empty<BatchInput>()).ToDictionary(b => b.Id);
        var errors = new List<string>();
        foreach (var a in allocations ?? Enumerable.Empty<Allocation>())
        {
            if (!byId.TryGetValue(a.BatchId, out var b))
            {
                errors.Add($"batch {a.BatchNumber} no longer exists");
                continue;
            }
            if (blockExpired && b.ExpiryDate.HasValue && b.ExpiryDate.Value.Date < todayDate)
            {
                errors.Add($"batch {b.BatchNumber} expired on {b.ExpiryDate:yyyy-MM-dd} — sale blocked");
                continue;
            }
            if (a.Qty > b.AvailableQty + 1e-9m)
                errors.Add($"only {b.AvailableQty} available in batch {b.BatchNumber}");
            if (minShelfDays > 0 && b.ExpiryDate.HasValue)
            {
                var left = (b.ExpiryDate.Value.Date - todayDate).Days;
                if (left < minShelfDays)
                    errors.Add($"batch {b.BatchNumber} has {left} day(s) left, minimum {minShelfDays} required");
            }
        }
        return errors;
    }
}
