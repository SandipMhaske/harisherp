using System.Globalization;
using System.Text.RegularExpressions;

namespace HarishERP.Domain.Services;

// Port of legacy utils.js expiry helpers: statuses are derived on read, never stored.
public static partial class ExpiryCalculator
{
    public static int? DaysLeft(string? expiryDate, string today)
    {
        var exp = ParseDay(expiryDate);
        var reference = ParseDay(today);
        return exp is null || reference is null ? null : (exp.Value.Date - reference.Value.Date).Days;
    }

    public static string Status(decimal availableQty, bool blocked, bool quarantined, DateTime? expiryDate, int warningDays, string today)
    {
        if (availableQty <= 0) return "DEPLETED";
        if (blocked) return "BLOCKED";
        if (quarantined) return "QUARANTINED";
        if (expiryDate is null) return "VALID";

        var left = DaysLeft(expiryDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), today);
        if (left is null) return "VALID"; // invalid date is migration-safe, like a missing one
        if (left < 0) return "EXPIRED";
        if (left == 0) return "EXPIRING_TODAY";
        return left <= Math.Max(0, warningDays) ? "EXPIRING_SOON" : "VALID";
    }

    public static string Label(string status) => status switch
    {
        "VALID" => "Valid",
        "EXPIRING_SOON" => "Expiring Soon",
        "EXPIRING_TODAY" => "Expires Today",
        "EXPIRED" => "Expired",
        "BLOCKED" => "Blocked",
        "QUARANTINED" => "Quarantined",
        "DEPLETED" => "Depleted",
        _ => status
    };

    private static DateTime? ParseDay(string? value)
    {
        var s = value ?? "";
        if (s.Length > 10) s = s[..10];
        return DayPattern().IsMatch(s) && DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex DayPattern();
}
