using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class ExpiryCalculatorTests
{
    private const string Today = "2026-11-29";

    [Theory]
    [InlineData("2026-11-29", 0)]
    [InlineData("2026-11-28", -1)]
    [InlineData("2026-12-01", 2)]
    public void DaysLeft_MatchesLegacyWholeDayDifference(string expiry, int expected)
        => Assert.Equal(expected, ExpiryCalculator.DaysLeft(expiry, Today));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-date")]
    [InlineData("2026-02-30")]
    public void DaysLeft_IsNull_ForInvalidDates(string? expiry)
        => Assert.Null(ExpiryCalculator.DaysLeft(expiry, Today));

    [Fact]
    public void Status_FollowsLegacyPriority()
    {
        var expired = new DateTime(2026, 11, 28);
        var today = new DateTime(2026, 11, 29);
        var soon = new DateTime(2026, 12, 10);

        Assert.Equal("DEPLETED", ExpiryCalculator.Status(0, true, true, expired, 30, Today));
        Assert.Equal("BLOCKED", ExpiryCalculator.Status(5, true, true, expired, 30, Today));
        Assert.Equal("QUARANTINED", ExpiryCalculator.Status(5, false, true, expired, 30, Today));
        Assert.Equal("VALID", ExpiryCalculator.Status(5, false, false, null, 30, Today));
        Assert.Equal("EXPIRED", ExpiryCalculator.Status(5, false, false, expired, 30, Today));
        Assert.Equal("EXPIRING_TODAY", ExpiryCalculator.Status(5, false, false, today, 30, Today));
        Assert.Equal("EXPIRING_SOON", ExpiryCalculator.Status(5, false, false, soon, 30, Today));
        Assert.Equal("EXPIRING_TODAY", ExpiryCalculator.Status(5, false, false, today, 0, Today)); // today wins over warningDays
        Assert.Equal("VALID", ExpiryCalculator.Status(5, false, false, soon, -1, Today));
    }

    [Fact]
    public void Label_MatchesLegacyText()
    {
        Assert.Equal("Expires Today", ExpiryCalculator.Label("EXPIRING_TODAY"));
        Assert.Equal("Expiring Soon", ExpiryCalculator.Label("EXPIRING_SOON"));
        Assert.Equal("Quarantined", ExpiryCalculator.Label("QUARANTINED"));
        Assert.Equal("Unknown", ExpiryCalculator.Label("Unknown"));
    }
}
