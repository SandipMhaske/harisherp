using System.Text.Json;
using HarishERP.Domain.Services;

namespace HarishERP.Tests;

// Golden regression cases for the C# invoice calculator. The fixture is synthetic
// (no real customer data) and its expected totals are the reviewed baseline output.
public class HistoricalBillFixtureTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private sealed class FixtureFile
    {
        public string Source { get; set; } = "";
        public int BillFiles { get; set; }
        public int StoredTotalMatches { get; set; }
        public int StoredTotalMismatches { get; set; }
        public List<HistoricalCase> Cases { get; set; } = new();
    }

    private sealed class HistoricalCase
    {
        public string Id { get; set; } = "";
        public BillInput Input { get; set; } = new();
        public Dictionary<string, JsonElement> Expected { get; set; } = new();
    }

    private sealed class BillInput
    {
        public string ProfileCountry { get; set; } = "";
        public string ProfileState { get; set; } = "";
        public string ProfileGstin { get; set; } = "";
        public string ClientState { get; set; } = "";
        public string ClientGstin { get; set; } = "";
        public bool ClientIsSEZ { get; set; }
        public string PlaceOfSupply { get; set; } = "";
        public bool ShowGST { get; set; }
        public bool TaxInclusive { get; set; }
        public bool ReverseCharge { get; set; }
        public bool ShowRoundOff { get; set; }
        public decimal InvoiceDiscountValue { get; set; }
        public string InvoiceDiscountType { get; set; } = "fixed";
        public decimal TcsRate { get; set; }
        public decimal TdsRate { get; set; }
        public decimal TcsCumulativeThisYear { get; set; }
        public decimal TdsCumulativeThisYear { get; set; }
        public bool ShowTCS { get; set; }
        public bool ShowTDS { get; set; }
        public List<BillLine> Items { get; set; } = new();
    }

    private sealed class BillLine
    {
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Discount { get; set; }
        public string DiscountType { get; set; } = "fixed";
        public decimal TaxPercent { get; set; }
        public decimal CessPercent { get; set; }
    }

    [Fact]
    public void HistoricalBillTotals_MatchGoldenFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "historical-bill-totals.json");
        var fixture = JsonSerializer.Deserialize<FixtureFile>(File.ReadAllText(path), Options)!;
        Assert.Equal(0, fixture.StoredTotalMismatches);
        Assert.True(fixture.Cases.Count >= 50, "fixture must cover a broad spread of synthetic cases");

        var failures = new List<string>();
        foreach (var c in fixture.Cases)
        {
            var input = new InvoiceCalculator.InvoiceInput(
                c.Input.Items.Select(i => new InvoiceCalculator.LineInput(
                    i.Quantity, i.Rate, i.Discount, i.DiscountType, i.TaxPercent, i.CessPercent)).ToList(),
                c.Input.ProfileCountry, c.Input.ProfileState, c.Input.ProfileGstin,
                c.Input.ClientState, c.Input.ClientGstin, c.Input.ClientIsSEZ, c.Input.PlaceOfSupply,
                c.Input.ShowGST, c.Input.TaxInclusive, c.Input.ReverseCharge, c.Input.ShowRoundOff,
                c.Input.InvoiceDiscountValue, c.Input.InvoiceDiscountType,
                c.Input.TcsRate, c.Input.TdsRate, c.Input.TcsCumulativeThisYear, c.Input.TdsCumulativeThisYear,
                c.Input.ShowTCS, c.Input.ShowTDS);
            var r = InvoiceCalculator.Calculate(input);

            Check(c, failures, "subtotal", r.Subtotal);
            Check(c, failures, "totalDiscount", r.TotalDiscount);
            Check(c, failures, "taxableAmount", r.TaxableAmount);
            Check(c, failures, "cgst", r.Cgst);
            Check(c, failures, "sgst", r.Sgst);
            Check(c, failures, "utgst", r.Utgst);
            Check(c, failures, "igst", r.Igst);
            Check(c, failures, "cess", r.Cess);
            Check(c, failures, "tcsAmount", r.TcsAmount);
            Check(c, failures, "tdsAmount", r.TdsAmount);
            Check(c, failures, "roundOff", r.RoundOff);
            Check(c, failures, "invoiceDiscountAmount", r.InvoiceDiscountAmount);
            Check(c, failures, "total", r.Total);
            Check(c, failures, "netReceivable", r.NetReceivable);
            Check(c, failures, "totalTaxAmount", r.TotalTaxAmount);
            CheckFlag(c, failures, "isInterstate", r.IsInterstate);
            CheckFlag(c, failures, "isIntraUT", r.IsIntraUT);
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures.Take(25)));
    }

    private static void Check(HistoricalCase c, List<string> failures, string field, decimal actual)
    {
        var expected = c.Expected[field].GetDecimal();
        if (Math.Abs(expected - actual) > 0.011m)
            failures.Add($"{c.Id}.{field}: expected={expected}, actual={actual}");
    }

    private static void CheckFlag(HistoricalCase c, List<string> failures, string field, bool actual)
    {
        var expected = c.Expected[field].GetBoolean();
        if (expected != actual)
            failures.Add($"{c.Id}.{field}: expected={expected}, actual={actual}");
    }
}
