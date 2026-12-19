using System.Text.Json;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;

namespace HarishERP.Tests;

// Golden regression cases for SQL-backed accounting reports using synthetic
// journal entries.
public class AccountingReportFixtureTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed class Fixture
    {
        public List<EntryDto> Entries { get; set; } = new();
        public JsonElement Expected { get; set; }
    }

    private sealed class EntryDto
    {
        public string LegacyId { get; set; } = "";
        public DateTime Date { get; set; }
        public string Ref { get; set; } = "";
        public string RefType { get; set; } = "";
        public string Narration { get; set; } = "";
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public List<LineDto> Lines { get; set; } = new();
    }

    private sealed class LineDto
    {
        public string Account { get; set; } = "";
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
    }

    [Fact]
    public void AccountingReports_MatchGoldenFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "accounting-reports.json");
        var fixture = JsonSerializer.Deserialize<Fixture>(File.ReadAllText(path), Json)!;
        var entries = fixture.Entries.Select(e => new JournalEntry
        {
            LegacyId = e.LegacyId, Date = e.Date, Ref = e.Ref, RefType = e.RefType, Narration = e.Narration,
            TotalDebit = e.TotalDebit, TotalCredit = e.TotalCredit,
            Lines = e.Lines.Select(l => new JournalLine { Account = l.Account, Debit = l.Debit, Credit = l.Credit }).ToList()
        }).ToList();

        var failures = new List<string>();

        var expectedTrial = fixture.Expected.GetProperty("trialBalance");
        var trial = JsonSerializer.SerializeToElement(AccountingReports.TrialBalance(entries, null, null), Json);
        Money(failures, "trial.totalDebit", expectedTrial.GetProperty("totalDebit").GetDecimal(), trial.GetProperty("totalDebit").GetDecimal());
        Money(failures, "trial.totalCredit", expectedTrial.GetProperty("totalCredit").GetDecimal(), trial.GetProperty("totalCredit").GetDecimal());
        var csharpTrial = trial.GetProperty("rows").EnumerateArray().ToDictionary(r => r.GetProperty("code").GetString() ?? "");
        foreach (var row in expectedTrial.GetProperty("rows").EnumerateArray())
        {
            var code = row.GetProperty("code").GetString() ?? "";
            if (!csharpTrial.TryGetValue(code, out var actual)) { failures.Add($"trial row missing: {code}"); continue; }
            Money(failures, $"trial.{code}.debit", row.GetProperty("debit").GetDecimal(), actual.GetProperty("debit").GetDecimal());
            Money(failures, $"trial.{code}.credit", row.GetProperty("credit").GetDecimal(), actual.GetProperty("credit").GetDecimal());
        }

        var expectedPl = fixture.Expected.GetProperty("profitLoss");
        var pl = JsonSerializer.SerializeToElement(AccountingReports.ProfitLoss(entries, null, null), Json);
        foreach (var field in new[] { "totalIncome", "totalExpenses", "netProfit" })
            Money(failures, $"pl.{field}", expectedPl.GetProperty(field).GetDecimal(), pl.GetProperty(field).GetDecimal());

        var expectedBs = fixture.Expected.GetProperty("balanceSheet");
        var bs = JsonSerializer.SerializeToElement(AccountingReports.BalanceSheet(entries, null, null), Json);
        Money(failures, "bs.assets.total", expectedBs.GetProperty("assets").GetProperty("total").GetDecimal(), bs.GetProperty("assets").GetProperty("total").GetDecimal());
        Money(failures, "bs.liabilities.total", expectedBs.GetProperty("liabilities").GetProperty("total").GetDecimal(), bs.GetProperty("liabilities").GetProperty("total").GetDecimal());
        Money(failures, "bs.equity.total", expectedBs.GetProperty("equity").GetProperty("total").GetDecimal(), bs.GetProperty("equity").GetProperty("total").GetDecimal());

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures.Take(25)));
    }

    private static void Money(List<string> failures, string name, decimal expected, decimal actual)
    {
        if (Math.Abs(expected - actual) > 0.011m) failures.Add($"{name}: expected={expected}, actual={actual}");
    }
}
