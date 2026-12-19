using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

// Port of the legacy src/utils/accounting.js posting rules. Entries are built
// in memory so controllers can add them in the same SaveChanges transaction.
public static class JournalPosting
{
    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static JournalLine Line(string account, decimal debit, decimal credit) => new()
    {
        Account = account,
        Debit = R2(debit),
        Credit = R2(credit)
    };

    private static JournalEntry Make(DateTime date, string reference, string refType, string narration, List<JournalLine> lines)
    {
        var totalDebit = R2(lines.Sum(l => l.Debit));
        var totalCredit = R2(lines.Sum(l => l.Credit));
        if (Math.Abs(totalDebit - totalCredit) > 0.02m)
            throw new InvalidOperationException($"Journal entry {reference} is unbalanced: Dr {totalDebit} != Cr {totalCredit}");
        return new JournalEntry
        {
            Date = date.Date,
            Ref = reference,
            RefType = refType,
            Narration = narration,
            Lines = lines,
            TotalDebit = totalDebit,
            TotalCredit = totalCredit
        };
    }

    // Legacy behaviour: a save with the same ref replaces the old entry.
    public static async Task PostOrReplace(AppDbContext db, JournalEntry entry, CancellationToken ct = default)
    {
        var existing = await db.JournalEntries.Include(j => j.Lines)
            .Where(j => j.Ref == entry.Ref).ToListAsync(ct);
        foreach (var old in existing)
        {
            db.JournalLines.RemoveRange(old.Lines);
            db.JournalEntries.Remove(old);
        }
        db.JournalEntries.Add(entry);
    }

    // Remove any journal entry posted for a document reference (used when the document is trashed/purged/deleted).
    public static async Task RemoveByRefAsync(AppDbContext db, string reference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reference)) return;
        var existing = await db.JournalEntries.Include(j => j.Lines)
            .Where(j => j.Ref == reference).ToListAsync(ct);
        foreach (var old in existing)
        {
            db.JournalLines.RemoveRange(old.Lines);
            db.JournalEntries.Remove(old);
        }
    }

    // Purchase/payment journal refs are generated per payment; match the purchase narration instead.
    public static async Task RemovePurchasePaymentsAsync(AppDbContext db, Purchase p, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(p.InvoiceNumber)) return;
        var marker = $" for purchase {p.InvoiceNumber}";
        var existing = await db.JournalEntries.Include(j => j.Lines)
            .Where(j => j.RefType == "purchase-payment" && j.Narration.Contains(marker)).ToListAsync(ct);
        foreach (var old in existing)
        {
            db.JournalLines.RemoveRange(old.Lines);
            db.JournalEntries.Remove(old);
        }
    }

    private static void Balance(List<JournalLine> lines, string account, bool adjustDebit)
    {
        var diff = R2(lines.Sum(l => l.Debit) - lines.Sum(l => l.Credit));
        if (Math.Abs(diff) <= 0.01m) return;
        var target = lines.FirstOrDefault(l => l.Account == account)
            ?? throw new InvalidOperationException($"Cannot balance journal entry: no {account} line");
        if (adjustDebit) target.Debit = R2(target.Debit - diff);
        else target.Credit = R2(target.Credit + diff);
    }

    public static JournalEntry BuildInvoice(Invoice inv) => inv.InvoiceType == "credit-note"
        ? BuildCreditNote(inv)
        : BuildSalesInvoice(inv);

    private static JournalEntry BuildSalesInvoice(Invoice inv)
    {
        var total = R2(inv.Total);
        var totalTax = R2(inv.TotalTaxAmount);
        var taxable = R2(inv.TaxableAmount);
        var cgst = R2(inv.Cgst);
        var sgst = R2(inv.Sgst);
        var igst = R2(inv.Igst);
        var cess = R2(inv.Cess);
        var tds = R2(inv.TdsAmount);
        var tcs = R2(inv.TcsAmount);

        if (taxable == 0 && totalTax > 0) taxable = R2(total - totalTax - tcs + tds);
        if (cgst == 0 && sgst == 0 && igst == 0 && totalTax > 0)
        {
            igst = R2(inv.Igst);
            if (igst == 0)
            {
                cgst = R2(totalTax / 2);
                sgst = R2(totalTax - cgst);
            }
        }

        bool interstate = igst > 0 && cgst == 0;
        var salesAccount = interstate ? "4120" : "4110";
        var lines = new List<JournalLine>
        {
            Line("1130", total - tds, 0),
            Line(salesAccount, 0, taxable)
        };
        if (cgst > 0) lines.Add(Line("2120", 0, cgst));
        if (sgst > 0) lines.Add(Line("2130", 0, sgst));
        if (igst > 0) lines.Add(Line("2140", 0, igst));
        if (cess > 0) lines.Add(Line("2180", 0, cess));
        if (tds > 0) lines.Add(Line("1180", tds, 0));
        if (tcs > 0) lines.Add(Line("2160", 0, tcs));
        Balance(lines, salesAccount, adjustDebit: false);

        return Make(inv.InvoiceDate, $"bill-{inv.InvoiceNumber}", "invoice",
            $"Sales invoice {inv.InvoiceNumber} to {inv.ClientNameSnapshot}".Trim(), lines);
    }

    private static JournalEntry BuildCreditNote(Invoice inv)
    {
        var total = R2(inv.Total);
        var totalTax = R2(inv.TotalTaxAmount);
        var taxable = R2(inv.TaxableAmount);
        var cgst = R2(inv.Cgst);
        var sgst = R2(inv.Sgst);
        var igst = R2(inv.Igst);
        var cess = R2(inv.Cess);

        if (taxable == 0 && totalTax > 0) taxable = R2(total - totalTax);
        if (cgst == 0 && sgst == 0 && igst == 0 && totalTax > 0)
        {
            cgst = R2(totalTax / 2);
            sgst = R2(totalTax - cgst);
        }

        bool interstate = igst > 0 && cgst == 0;
        var lines = new List<JournalLine> { Line("4200", taxable, 0) };
        if (cgst > 0) lines.Add(Line("2120", cgst, 0));
        if (sgst > 0) lines.Add(Line("2130", sgst, 0));
        if (igst > 0) lines.Add(Line("2140", igst, 0));
        if (cess > 0) lines.Add(Line("2180", cess, 0));
        lines.Add(Line("1130", 0, total));
        Balance(lines, "4200", adjustDebit: true);

        return Make(inv.InvoiceDate, $"bill-{inv.InvoiceNumber}", "credit-note",
            $"Credit note {inv.InvoiceNumber} — {inv.ClientNameSnapshot}".Trim(), lines);
    }

    public static JournalEntry BuildReceipt(Receipt r)
    {
        var amount = R2(r.Amount);
        var mode = (r.PaymentMode ?? "cash").ToLowerInvariant();
        var cashAccount = mode is "bank" or "upi" or "cheque" or "card" or "bank transfer" ? "1120" : "1110";
        var lines = new List<JournalLine>
        {
            Line(cashAccount, amount, 0),
            Line("1130", 0, amount)
        };
        return Make(r.Date, r.Id.ToString(), "receipt",
            $"Receipt {r.ReceiptNo} from {r.ClientName}".Trim(), lines);
    }

    public static JournalEntry BuildPurchase(Purchase p)
    {
        var total = R2(p.TotalAmount);
        var taxable = R2(p.TaxableAmount > 0 ? p.TaxableAmount : total - p.TotalTax);
        var tax = R2(p.TotalTax);
        var cgst = p.Interstate ? 0 : R2(tax / 2);
        var sgst = p.Interstate ? 0 : R2(tax / 2);
        var igst = p.Interstate ? R2(tax) : 0;
        var purchaseAccount = p.Interstate ? "5220" : "5210";

        var lines = new List<JournalLine> { Line(purchaseAccount, taxable, 0) };
        if (cgst > 0) lines.Add(Line("1150", cgst, 0));
        if (sgst > 0) lines.Add(Line("1160", sgst, 0));
        if (igst > 0) lines.Add(Line("1170", igst, 0));
        lines.Add(Line("2110", 0, total));
        Balance(lines, purchaseAccount, adjustDebit: true);

        return Make(p.Date, p.Id.ToString(), "purchase",
            $"Purchase {p.InvoiceNumber} from {p.SupplierName}".Trim(), lines);
    }

    public static JournalEntry BuildPurchasePayment(Purchase p, decimal amount, string? mode, DateTime date)
    {
        var amt = R2(amount);
        var cashAccount = (mode ?? "bank transfer").ToLowerInvariant() == "cash" ? "1110" : "1120";
        var lines = new List<JournalLine>
        {
            Line("2110", amt, 0),
            Line(cashAccount, 0, amt)
        };
        return Make(date, $"purpay_{DateTime.UtcNow.Ticks}", "purchase-payment",
            $"Payment to {p.SupplierName} for purchase {p.InvoiceNumber}".Trim(), lines);
    }

    // Year-end closing. Corrected sign convention: legacy posted the P&L carry-forward
    // backwards (profit as Dr 3200) and its route threw because r2 was undefined.
    public static List<JournalEntry> BuildYearEndClosing(IEnumerable<JournalEntry> entries, DateOnly date)
    {
        var nets = new Dictionary<string, decimal>();
        foreach (var entry in entries)
        foreach (var line in entry.Lines)
        {
            nets.TryGetValue(line.Account, out var net);
            nets[line.Account] = net + line.Debit - line.Credit;
        }

        var types = AccountingReports.LedgerAccounts.ToDictionary(a => a.Code, a => a.Type);
        var income = types.Where(a => a.Value == "income" && Math.Abs(R2(nets.GetValueOrDefault(a.Key))) > 0.01m)
            .OrderBy(a => a.Key)
            .Select(a => (Code: a.Key, Balance: R2(-nets[a.Key]))).ToList();
        var expense = types.Where(a => a.Value == "expense" && Math.Abs(R2(nets.GetValueOrDefault(a.Key))) > 0.01m)
            .OrderBy(a => a.Key)
            .Select(a => (Code: a.Key, Balance: R2(nets[a.Key]))).ToList();
        if (income.Count == 0 && expense.Count == 0) return new();

        var lines = new List<JournalLine>();
        foreach (var a in income)
        {
            lines.Add(Line(a.Code, a.Balance, 0));
            lines.Add(Line("3300", 0, a.Balance));
        }
        foreach (var a in expense)
        {
            lines.Add(Line("3300", a.Balance, 0));
            lines.Add(Line(a.Code, 0, a.Balance));
        }

        var when = date.ToDateTime(TimeOnly.MinValue);
        var result = new List<JournalEntry>
        {
            Make(when, $"closing_{date:yyyy-MM-dd}", "closing",
                "Year-end closing — income & expenses to Current Year P&L", lines)
        };

        var netPL = R2(lines.Where(l => l.Account == "3300").Sum(l => l.Credit - l.Debit));
        if (Math.Abs(netPL) >= 0.01m)
        {
            var carry = netPL > 0
                ? new List<JournalLine> { Line("3300", netPL, 0), Line("3200", 0, netPL) }
                : new List<JournalLine> { Line("3200", -netPL, 0), Line("3300", 0, -netPL) };
            result.Add(Make(when, $"carryfwd_{date:yyyy-MM-dd}", "closing",
                "Year-end carry-forward — Current Year P&L to Retained Earnings", carry));
        }
        return result;
    }

    public static JournalEntry BuildExpense(Expense e)
    {
        var amount = R2(e.Amount);
        var gstAmount = R2(e.GstAmount);
        var total = R2(amount + gstAmount);
        var mode = (e.PaymentMode ?? "cash").ToLowerInvariant();
        var cashAccount = mode is "bank transfer" or "upi" or "cheque" or "card" ? "1120" : "1110";

        var lines = new List<JournalLine> { Line(AccountingReports.ExpenseAccountCode(e.Category), amount, 0) };
        if (gstAmount > 0)
        {
            if (e.Interstate) lines.Add(Line("1170", gstAmount, 0));
            else
            {
                lines.Add(Line("1150", R2(gstAmount / 2), 0));
                lines.Add(Line("1160", R2(gstAmount / 2), 0));
            }
        }
        lines.Add(Line(cashAccount, 0, total));

        return Make(e.Date, e.Id.ToString(), "expense",
            $"{e.Category} — {e.Description}".Trim(), lines);
    }

    // Legacy accounting.js `postInvoicePayment`: customer payment against an invoice (Dr cash/bank, Cr receivable).
    public static JournalEntry BuildInvoicePayment(Guid billId, string? invoiceNumber, string? clientName,
        decimal amount, string? mode, DateTime date)
    {
        var amt = R2(amount);
        var m = (mode ?? "cash").ToLowerInvariant();
        var cashAccount = m is "bank" or "upi" or "cheque" or "card" or "bank transfer" ? "1120" : "1110";
        var lines = new List<JournalLine>
        {
            Line(cashAccount, amt, 0),
            Line("1130", 0, amt)
        };
        return Make(date, $"pay_{billId}_{amt}_{date:yyyy-MM-dd}", "receipt",
            $"Payment received {invoiceNumber ?? billId.ToString()} from {clientName} via {mode ?? "cash"}".Trim(), lines);
    }

    // Legacy accounting.js `reverseEntry`: mirror every line, keep the reference, new date/narration.
    public static JournalEntry BuildReversal(JournalEntry original, DateTime? newDate = null, string? narration = null)
    {
        var lines = original.Lines.Select(l => Line(l.Account, l.Credit, l.Debit)).ToList();
        return Make(newDate ?? original.Date, original.Ref, "reversal",
            string.IsNullOrWhiteSpace(narration) ? $"Reversal of {original.Id}" : narration, lines);
    }

    // Legacy accounting.js `postOpeningBalance`: one compound entry for carried-forward balances.
    public static JournalEntry BuildOpeningBalance(IEnumerable<JournalLine> entries, DateTime date)
    {
        var lines = entries.Select(l => Line(l.Account ?? "", l.Debit, l.Credit)).ToList();
        return Make(date, $"opening_{date:yyyy-MM-dd}", "opening",
            $"Opening balances as of {date:yyyy-MM-dd}", lines);
    }
}
