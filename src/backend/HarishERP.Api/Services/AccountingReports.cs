using System.Text.Json;
using HarishERP.Domain.Entities;

namespace HarishERP.Api.Services;

public sealed record ChartAccount(string Code, string Name, string Type, string? Group, bool IsGroup);

// Port of the legacy src/utils/accounting.js report calculations so SQL-backed
// journal entries produce the same balances, trial balance, P&L and balance sheet.
public static class AccountingReports
{
    private sealed record Totals(string Code, decimal Debit, decimal Credit)
    {
        public decimal Net => Debit - Credit;
        public decimal Balance =>
            LedgerAccounts.FirstOrDefault(a => a.Code == Code) is { } a && (a.Type == "asset" || a.Type == "expense")
                ? Net : -Net;
    }

    private sealed record TrialRow(string Code, string Name, string Type, decimal Debit, decimal Credit);
    private sealed record AmountRow(string Code, string Name, decimal Amount);
    public sealed record LedgerRow(DateOnly Date, string Ref, string RefType, string Narration, decimal Debit, decimal Credit, decimal Balance);

    private static readonly Lazy<List<ChartAccount>> Accounts = new(LoadChart);
    private static readonly Lazy<Dictionary<string, string>> ExpenseMap = new(LoadExpenseMap);

    public static IReadOnlyList<ChartAccount> LedgerAccounts => Accounts.Value.Where(a => !a.IsGroup).ToList();

    public static string ExpenseAccountCode(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "5990";
        return ExpenseMap.Value.TryGetValue(category, out var code) ? code : "5990";
    }

    private static Dictionary<string, string> LoadExpenseMap()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "chart-of-accounts.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("expenseCategoryMap").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString() ?? "5990");
    }

    private static List<ChartAccount> LoadChart()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "chart-of-accounts.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("accounts").EnumerateArray()
            .Select(a => new ChartAccount(
                Get(a, "code"), Get(a, "name"), Get(a, "type"),
                a.TryGetProperty("group", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null,
                a.TryGetProperty("isGroup", out var ig) && ig.ValueKind == JsonValueKind.True))
            .ToList();
    }

    private static string Get(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static IEnumerable<JournalEntry> InRange(IEnumerable<JournalEntry> entries, DateOnly? from, DateOnly? to) =>
        entries.Where(e => (!from.HasValue || DateOnly.FromDateTime(e.Date) >= from.Value) &&
                           (!to.HasValue || DateOnly.FromDateTime(e.Date) <= to.Value));

    private static Dictionary<string, Totals> LedgerBalances(IEnumerable<JournalEntry> entries, DateOnly? from, DateOnly? to)
    {
        var acc = new Dictionary<string, (decimal Debit, decimal Credit)>();
        foreach (var entry in InRange(entries, from, to))
        foreach (var line in entry.Lines)
        {
            acc.TryGetValue(line.Account, out var prev);
            acc[line.Account] = (prev.Debit + line.Debit, prev.Credit + line.Credit);
        }
        return acc.ToDictionary(kv => kv.Key, kv => new Totals(kv.Key, kv.Value.Debit, kv.Value.Credit));
    }

    public static object TrialBalance(IEnumerable<JournalEntry> entries, DateOnly? from, DateOnly? to)
    {
        var balances = LedgerBalances(entries, from, to);
        var rows = new List<TrialRow>();
        foreach (var a in LedgerAccounts)
        {
            if (!balances.TryGetValue(a.Code, out var b)) continue;
            var net = b.Net;
            if (Math.Abs(net) < 0.01m) continue;
            rows.Add(new TrialRow(a.Code, a.Name, a.Type, net > 0 ? R2(net) : 0m, net < 0 ? R2(-net) : 0m));
        }
        return new { rows, totalDebit = R2(rows.Sum(r => r.Debit)), totalCredit = R2(rows.Sum(r => r.Credit)) };
    }

    public static object ProfitLoss(IEnumerable<JournalEntry> entries, DateOnly? from, DateOnly? to)
    {
        var balances = LedgerBalances(entries, from, to);
        var income = new List<AmountRow>();
        var expenses = new List<AmountRow>();
        foreach (var a in LedgerAccounts)
        {
            if (!balances.TryGetValue(a.Code, out var b)) continue;
            var balance = b.Balance;
            if (Math.Abs(balance) < 0.01m) continue;
            if (a.Type == "income") income.Add(new AmountRow(a.Code, a.Name, R2(balance)));
            else if (a.Type == "expense") expenses.Add(new AmountRow(a.Code, a.Name, R2(-balance)));
        }
        var totalIncome = income.Sum(r => r.Amount);
        var totalExpenses = expenses.Sum(r => r.Amount);
        return new { income, expenses, totalIncome = R2(totalIncome), totalExpenses = R2(totalExpenses), netProfit = R2(totalIncome - totalExpenses) };
    }

    public static object BalanceSheet(IEnumerable<JournalEntry> entries, DateOnly? from, DateOnly? to)
    {
        var balances = LedgerBalances(entries, from, to);
        var currentAssets = new List<AmountRow>();
        var fixedAssets = new List<AmountRow>();
        var liabilities = new List<AmountRow>();
        var equity = new List<AmountRow>();
        foreach (var a in LedgerAccounts)
        {
            if (!balances.TryGetValue(a.Code, out var b)) continue;
            var balance = b.Balance;
            if (Math.Abs(balance) < 0.01m) continue;
            if (a.Type == "asset")
                (a.Group == "1200" ? fixedAssets : currentAssets).Add(new AmountRow(a.Code, a.Name, R2(balance)));
            else if (a.Type == "liability")
                liabilities.Add(new AmountRow(a.Code, a.Name, R2(Math.Abs(balance))));
            else if (a.Type == "equity")
                equity.Add(new AmountRow(a.Code, a.Name, R2(balance)));
        }
        var tc = currentAssets.Sum(r => r.Amount);
        var tf = fixedAssets.Sum(r => r.Amount);
        var tl = liabilities.Sum(r => r.Amount);
        var te = equity.Sum(r => r.Amount);
        return new
        {
            assets = new { current = currentAssets, @fixed = fixedAssets, totalCurrent = R2(tc), totalFixed = R2(tf), total = R2(tc + tf) },
            liabilities = new { current = liabilities, totalCurrent = R2(tl), total = R2(tl) },
            equity = new { items = equity, total = R2(te) }
        };
    }

    public static List<LedgerRow> AccountLedger(IEnumerable<JournalEntry> entries, string account, DateOnly? from, DateOnly? to)
    {
        decimal running = 0;
        var rows = new List<LedgerRow>();
        foreach (var entry in InRange(entries, from, to).OrderBy(e => e.Date).ThenBy(e => e.LegacyId))
        foreach (var line in entry.Lines.Where(l => l.Account == account))
        {
            running += line.Debit - line.Credit;
            rows.Add(new LedgerRow(DateOnly.FromDateTime(entry.Date), entry.Ref, entry.RefType, entry.Narration, line.Debit, line.Credit, running));
        }
        return rows;
    }
}
