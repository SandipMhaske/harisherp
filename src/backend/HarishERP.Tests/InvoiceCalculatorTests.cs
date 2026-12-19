using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class InvoiceCalculatorTests
{
    [Fact]
    public void SimpleIntraState()
    {
        var input = new InvoiceCalculator.InvoiceInput(
            new[] { new InvoiceCalculator.LineInput(10, 100, 0, "fixed", 18, 0) },
            "India", "Maharashtra", "", "Maharashtra", "", false, "Maharashtra",
            ShowGST: true, TaxInclusive: false, ReverseCharge: false, ShowRoundOff: true,
            InvoiceDiscountValue: 0, InvoiceDiscountType: "fixed",
            TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
            ShowTCS: false, ShowTDS: false);
        var r = InvoiceCalculator.Calculate(input);
        Assert.Equal(1000m, r.Subtotal);
        Assert.Equal(1000m, r.TaxableAmount);
        Assert.Equal(90m, r.Cgst);
        Assert.Equal(90m, r.Sgst);
        Assert.Equal(0m, r.Igst);
        Assert.Equal(1180m, r.Total);
    }

    [Fact]
    public void InterState()
    {
        var input = new InvoiceCalculator.InvoiceInput(
            new[] { new InvoiceCalculator.LineInput(10, 100, 0, "fixed", 18, 0) },
            "India", "Maharashtra", "", "Karnataka", "", false, "Karnataka",
            ShowGST: true, TaxInclusive: false, ReverseCharge: false, ShowRoundOff: true,
            InvoiceDiscountValue: 0, InvoiceDiscountType: "fixed",
            TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
            ShowTCS: false, ShowTDS: false);
        var r = InvoiceCalculator.Calculate(input);
        Assert.Equal(180m, r.Igst);
        Assert.Equal(0m, r.Cgst);
        Assert.Equal(1180m, r.Total);
    }

    [Fact]
    public void TaxInclusive()
    {
        var input = new InvoiceCalculator.InvoiceInput(
            new[] { new InvoiceCalculator.LineInput(10, 118, 0, "fixed", 18, 0) },
            "India", "Maharashtra", "", "Maharashtra", "", false, "Maharashtra",
            ShowGST: true, TaxInclusive: true, ReverseCharge: false, ShowRoundOff: true,
            InvoiceDiscountValue: 0, InvoiceDiscountType: "fixed",
            TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
            ShowTCS: false, ShowTDS: false);
        var r = InvoiceCalculator.Calculate(input);
        Assert.Equal(1000m, Math.Round(r.TaxableAmount, 2));
        Assert.Equal(1180m, r.Total);
    }

    [Theory]
    [InlineData("simple intra", 1180, 90, 90, 0, 0, 0, 1000, 1000, 180, 0, 0, false, false)]
    [InlineData("interstate", 1180, 0, 0, 180, 0, 0, 1000, 1000, 180, 0, 0, true, false)]
    [InlineData("taxinclusive", 1180, 90, 90, 0, 0, 0, 1000, 1180, 180, 0, 0, false, false)]
    [InlineData("withcess", 1230, 90, 90, 0, 0, 50, 1000, 1000, 230, 0, 0, false, false)]
    [InlineData("invoicediscount", 1062, 90, 90, 0, 0, 0, 1000, 1000, 180, 0, 118, false, false)]
    [InlineData("billosupply", 1000, 0, 0, 0, 0, 0, 1000, 1000, 0, 0, 0, false, false)]
    [InlineData("utgst", 1180, 90, 0, 0, 90, 0, 1000, 1000, 180, 0, 0, false, true)]
    public void ParityWithJs(string name, decimal total, decimal cgst, decimal sgst, decimal igst, decimal utgst, decimal cess, decimal taxableAmount, decimal subtotal, decimal totalTaxAmount, decimal roundOff, decimal invDisc, bool isInterstate, bool isIntraUT)
    {
        bool taxInclusive = name == "taxinclusive";
        bool showGST = name != "billosupply";
        decimal cessPct = name == "withcess" ? 5 : 0;
        decimal invDiscValue = name == "invoicediscount" ? 10 : 0;
        string invDiscType = name == "invoicediscount" ? "percent" : "fixed";
        string state = name == "utgst" ? "Chandigarh" : "Maharashtra";
        string clientState = name == "interstate" ? "Karnataka" : state;
        var input = new InvoiceCalculator.InvoiceInput(
            new[] { new InvoiceCalculator.LineInput( name == "withcess" ? 5 : 10, name == "taxinclusive" ? 118 : (name == "withcess" ? 200 : 100), 0, "fixed", 18, cessPct) },
            "India", state, "", clientState, "", false, clientState,
            ShowGST: showGST, TaxInclusive: taxInclusive, ReverseCharge: false, ShowRoundOff: name == "invoicediscount",
            InvoiceDiscountValue: invDiscValue, InvoiceDiscountType: invDiscType,
            TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
            ShowTCS: false, ShowTDS: false);
        var r = InvoiceCalculator.Calculate(input);
        Assert.Equal(total, r.Total);
        Assert.Equal(cgst, r.Cgst);
        Assert.Equal(sgst, r.Sgst);
        Assert.Equal(igst, r.Igst);
        Assert.Equal(utgst, r.Utgst);
        Assert.Equal(cess, r.Cess);
        Assert.Equal(taxableAmount, r.TaxableAmount);
        Assert.Equal(subtotal, r.Subtotal);
        Assert.Equal(totalTaxAmount, r.TotalTaxAmount);
        Assert.Equal(roundOff, r.RoundOff);
        Assert.Equal(invDisc, r.InvoiceDiscountAmount);
        Assert.Equal(isInterstate, r.IsInterstate);
        Assert.Equal(isIntraUT, r.IsIntraUT);
    }

    [Theory]
    [InlineData("linepercentdisc", 1062, 81, 81, 0, 0, 0, 900, 1000, 162, 0, 100, 10, "percent", false, false)]
    [InlineData("fixeddisc", 1121, 85.5, 85.5, 0, 0, 0, 950, 1000, 171, 0, 50, 50, "fixed", false, false)]
    [InlineData("intercess", 1230, 0, 0, 180, 0, 50, 1000, 1000, 230, 0, 0, 0, "fixed", true, false)]
    [InlineData("multilines", 1435, 67.5, 67.5, 0, 0, 0, 1300, 1300, 135, 0, 0, 0, "fixed", false, false)]
    [InlineData("roundoff", 118, 9, 9, 0, 0, 0, 99.99, 99.99, 18, 0.01, 0, 0, "fixed", false, false)]
    public void ParityExtra(string name, decimal total, decimal cgst, decimal sgst, decimal igst, decimal utgst, decimal cess, decimal taxableAmount, decimal subtotal, decimal totalTaxAmount, decimal roundOff, decimal totalDiscount, decimal disc, string discType, bool isInterstate, bool isIntraUT)
    {
        var qty = name == "multilines" ? 0 : (name == "roundoff" ? 3 : (name == "linepercentdisc" || name == "fixeddisc" ? 10 : 5));
        var rate = name == "multilines" ? 0 : (name == "roundoff" ? 33.33m : (name == "linepercentdisc" || name == "fixeddisc" ? 100 : 200));
        var taxPct = name == "multilines" ? 0 : 18m;
        var cessPct = name == "intercess" ? 5m : 0m;
        if (name == "multilines")
        {
            var input = new InvoiceCalculator.InvoiceInput(
                new[] { new InvoiceCalculator.LineInput(2, 500, 0, "fixed", 12, 0), new InvoiceCalculator.LineInput(3, 100, 0, "fixed", 5, 0) },
                "India", "Maharashtra", "", "Maharashtra", "", false, "Maharashtra",
                ShowGST: true, TaxInclusive: false, ReverseCharge: false, ShowRoundOff: false,
                InvoiceDiscountValue: 0, InvoiceDiscountType: "fixed",
                TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
                ShowTCS: false, ShowTDS: false);
            var r = InvoiceCalculator.Calculate(input);
            Assert.Equal(total, r.Total);
            Assert.Equal(cgst, r.Cgst);
            Assert.Equal(sgst, r.Sgst);
            Assert.Equal(totalTaxAmount, r.TotalTaxAmount);
            Assert.Equal(totalDiscount, r.TotalDiscount);
            return;
        }
        var input2 = new InvoiceCalculator.InvoiceInput(
            new[] { new InvoiceCalculator.LineInput(qty, rate, disc, discType, taxPct == 0 ? 18 : taxPct, cessPct) },
            "India", "Maharashtra", "", name == "intercess" ? "Karnataka" : "Maharashtra", "", false, name == "intercess" ? "Karnataka" : "Maharashtra",
            ShowGST: true, TaxInclusive: false, ReverseCharge: false, ShowRoundOff: name == "roundoff",
            InvoiceDiscountValue: 0, InvoiceDiscountType: "fixed",
            TcsRate: 0, TdsRate: 0, TcsCumulativeThisYear: 0, TdsCumulativeThisYear: 0,
            ShowTCS: false, ShowTDS: false);
        var r2 = InvoiceCalculator.Calculate(input2);
        Assert.Equal(total, r2.Total);
        Assert.Equal(cgst, r2.Cgst);
        Assert.Equal(sgst, r2.Sgst);
        Assert.Equal(igst, r2.Igst);
        Assert.Equal(utgst, r2.Utgst);
        Assert.Equal(cess, r2.Cess);
        Assert.Equal(taxableAmount, r2.TaxableAmount);
        Assert.Equal(subtotal, r2.Subtotal);
        Assert.Equal(totalTaxAmount, r2.TotalTaxAmount);
        Assert.Equal(roundOff, r2.RoundOff);
        Assert.Equal(totalDiscount, r2.TotalDiscount);
        Assert.Equal(isInterstate, r2.IsInterstate);
        Assert.Equal(isIntraUT, r2.IsIntraUT);
    }
}