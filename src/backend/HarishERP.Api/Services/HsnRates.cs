using System.Text.Json;
using System.Text.RegularExpressions;

namespace HarishERP.Api.Services;

public sealed record HsnSuggestion(int Rate, string Label, string MatchedCode);

/// <summary>
/// Port of legacy `src/utils/hsnRates.js` (`HSN_RATES`, `SAC_RATES`, `suggestGstRate`).
/// Curated CBIC subset; a hint, never a lock — callers may override the suggested rate.
/// Matching order: full code, first 6 digits, first 4 digits. SAC table when code starts with 99.
/// </summary>
public static class HsnRates
{
    private sealed record Entry(int Rate, string Label);

    private static readonly Lazy<(Dictionary<string, Entry> Hsn, Dictionary<string, Entry> Sac)> Tables = new(Load);

    public static HsnSuggestion? Suggest(string? hsnOrSac)
    {
        if (string.IsNullOrWhiteSpace(hsnOrSac)) return null;
        var clean = Regex.Replace(hsnOrSac, @"\s+", "").ToUpperInvariant();
        if (!Regex.IsMatch(clean, @"^\d{4,8}$")) return null;

        var table = clean.StartsWith("99", StringComparison.Ordinal) ? Tables.Value.Sac : Tables.Value.Hsn;
        var candidates = new[] { clean, clean[..Math.Min(6, clean.Length)], clean[..4] };
        foreach (var key in candidates.Distinct())
        {
            if (table.TryGetValue(key, out var entry))
                return new HsnSuggestion(entry.Rate, entry.Label, key);
        }
        return null;
    }

    private static (Dictionary<string, Entry> Hsn, Dictionary<string, Entry> Sac) Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "hsn-rates.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));

        static Dictionary<string, Entry> Read(JsonElement root, string name) =>
            root.GetProperty(name).EnumerateObject().ToDictionary(
                p => p.Name,
                p => new Entry(p.Value.GetProperty("rate").GetInt32(), p.Value.GetProperty("label").GetString() ?? ""));

        return (Read(doc.RootElement, "hsn"), Read(doc.RootElement, "sac"));
    }
}
