using FluentAssertions;
using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class FefoAllocatorTests
{
    private static FefoAllocator.BatchInput Batch(string number, string? expiry, decimal qty,
        bool blocked = false, bool quarantined = false) =>
        new(Guid.NewGuid(), number, expiry is null ? null : DateTime.Parse(expiry), qty, blocked, quarantined);

    [Fact]
    public void Allocate_earliest_expiry_first()
    {
        var batches = new[] { Batch("LATE", "2027-06-01", 10), Batch("SOON", "2027-01-01", 5) };
        var result = FefoAllocator.Allocate(batches, 7);
        result.Allocations.Select(a => a.BatchNumber).Should().Equal("SOON", "LATE");
        result.Allocations[0].Qty.Should().Be(5);
        result.Allocations[1].Qty.Should().Be(2);
        result.Shortfall.Should().Be(0);
    }

    [Fact]
    public void Allocate_skips_expired_blocked_quarantined_and_empty()
    {
        var batches = new[]
        {
            Batch("EXPIRED", "2020-01-01", 10),
            Batch("BLOCKED", "2027-01-01", 10, blocked: true),
            Batch("QUAR", "2027-01-01", 10, quarantined: true),
            Batch("EMPTY", "2027-01-01", 0),
            Batch("OK", "2027-01-01", 3)
        };
        var result = FefoAllocator.Allocate(batches, 10);
        result.Allocations.Select(a => a.BatchNumber).Should().Equal("OK");
        result.Shortfall.Should().Be(7);
    }

    [Fact]
    public void Allocate_no_expiry_sorts_last()
    {
        var batches = new[] { Batch("NOEXP", null, 10), Batch("DATED", "2027-01-01", 10) };
        FefoAllocator.Allocate(batches, 5).Allocations[0].BatchNumber.Should().Be("DATED");
    }

    [Fact]
    public void Validate_flags_quantity_above_available()
    {
        var b = Batch("A", "2027-01-01", 2);
        var alloc = new[] { new FefoAllocator.Allocation(b.Id, b.BatchNumber, 3, b.ExpiryDate) };
        FefoAllocator.Validate(alloc, new[] { b }).Should().ContainSingle(e => e.Contains("only 2 available"));
    }

    [Fact]
    public void Validate_flags_min_shelf_days()
    {
        var b = Batch("A", "2026-12-10", 5);
        var alloc = new[] { new FefoAllocator.Allocation(b.Id, b.BatchNumber, 1, b.ExpiryDate) };
        var errors = FefoAllocator.Validate(alloc, new[] { b }, minShelfDays: 30,
            today: new DateTime(2026, 12, 3));
        errors.Should().ContainSingle(e => e.Contains("day(s) left"));
    }
}
