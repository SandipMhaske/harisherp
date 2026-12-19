using System.Text.Json;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;

namespace HarishERP.Tests;

// Golden regression cases for transaction journal postings using synthetic
// invoices, purchases, expenses and receipts.
public class JournalPostingFixtureTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private sealed record Fixture(List<PostingCase> Cases);
    private sealed record PostingCase(string Kind, JsonElement Input, ExpectedPosting Expected);
    private sealed record ExpectedPosting(string RefType, string Narration, List<ExpectedLine> Lines, decimal TotalDebit, decimal TotalCredit);
    private sealed record ExpectedLine(string Account, decimal Debit, decimal Credit);

    [Fact]
    public void TransactionPostings_MatchGoldenFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "journal-postings.json");
        var fixture = JsonSerializer.Deserialize<Fixture>(File.ReadAllText(path), Json)!;
        var failures = new List<string>();

        foreach (var c in fixture.Cases)
        {
            var actual = c.Kind switch
            {
                "invoice" => JournalPosting.BuildInvoice(InvoiceFrom(c.Input)),
                "purchase" => JournalPosting.BuildPurchase(PurchaseFrom(c.Input)),
                "expense" => JournalPosting.BuildExpense(ExpenseFrom(c.Input)),
                "receipt" => JournalPosting.BuildReceipt(ReceiptFrom(c.Input)),
                _ => throw new InvalidOperationException($"Unknown posting case: {c.Kind}")
            };
            Compare(c.Kind, c.Expected, actual, failures);
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures.Take(25)));
    }

    private static void Compare(string kind, ExpectedPosting expected, JournalEntry actual, List<string> failures)
    {
        var prefix = $"{kind} {actual.Narration}";
        if (expected.RefType != actual.RefType) failures.Add($"{prefix}: refType expected={expected.RefType}, actual={actual.RefType}");
        if (expected.Narration != actual.Narration) failures.Add($"{prefix}: narration expected={expected.Narration}, actual={actual.Narration}");
        Money(failures, $"{prefix} totalDebit", expected.TotalDebit, actual.TotalDebit);
        Money(failures, $"{prefix} totalCredit", expected.TotalCredit, actual.TotalCredit);
        if (expected.Lines.Count != actual.Lines.Count)
        {
            failures.Add($"{prefix}: line count expected={expected.Lines.Count}, actual={actual.Lines.Count}");
            return;
        }
        for (int i = 0; i < expected.Lines.Count; i++)
        {
            var e = expected.Lines[i];
            var a = actual.Lines[i];
            if (e.Account != a.Account) failures.Add($"{prefix}: line {i} account expected={e.Account}, actual={a.Account}");
            Money(failures, $"{prefix} line {i} debit", e.Debit, a.Debit);
            Money(failures, $"{prefix} line {i} credit", e.Credit, a.Credit);
        }
    }

    private static void Money(List<string> failures, string name, decimal expected, decimal actual)
    {
        if (Math.Abs(expected - actual) > 0.005m) failures.Add($"{name}: expected={expected}, actual={actual}");
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static decimal Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : 0m;
    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) && v.GetBoolean();
    private static DateTime Date(JsonElement e, string name) =>
        DateTime.TryParse(Str(e, name), out var d) ? d.Date : DateTime.UtcNow.Date;

    private static Invoice InvoiceFrom(JsonElement i) => new()
    {
        InvoiceNumber = Str(i, "invoiceNumber"),
        InvoiceType = Str(i, "invoiceType"),
        InvoiceDate = Date(i, "invoiceDate"),
        ClientNameSnapshot = Str(i, "clientName"),
        Total = Dec(i, "total"),
        TaxableAmount = Dec(i, "taxableAmount"),
        Cgst = Dec(i, "cgst"),
        Sgst = Dec(i, "sgst"),
        Igst = Dec(i, "igst"),
        Cess = Dec(i, "cess"),
        TdsAmount = Dec(i, "tdsAmount"),
        TcsAmount = Dec(i, "tcsAmount"),
        TotalTaxAmount = Dec(i, "totalTaxAmount")
    };

    private static Purchase PurchaseFrom(JsonElement i) => new()
    {
        Date = Date(i, "date"),
        SupplierName = Str(i, "supplierName"),
        InvoiceNumber = Str(i, "invoiceNumber"),
        TotalAmount = Dec(i, "totalAmount"),
        TotalTax = Dec(i, "totalTax"),
        TaxableAmount = Dec(i, "taxableAmount"),
        Interstate = Bool(i, "interstate")
    };

    private static Expense ExpenseFrom(JsonElement i) => new()
    {
        Date = Date(i, "date"),
        Category = Str(i, "category"),
        Description = Str(i, "description"),
        Amount = Dec(i, "amount"),
        GstAmount = Dec(i, "gstAmount"),
        PaymentMode = Str(i, "paymentMode"),
        Interstate = Bool(i, "interstate")
    };

    private static Receipt ReceiptFrom(JsonElement i) => new()
    {
        Date = Date(i, "date"),
        ReceiptNo = Str(i, "receiptNo"),
        ClientName = Str(i, "clientName"),
        Amount = Dec(i, "amount"),
        PaymentMode = Str(i, "paymentMode")
    };
}
