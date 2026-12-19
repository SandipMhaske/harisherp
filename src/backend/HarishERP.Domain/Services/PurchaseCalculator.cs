namespace HarishERP.Domain.Services;

public static class PurchaseCalculator
{
    public static PurchaseTotalsResult Compute(IEnumerable<(decimal Qty, decimal Rate, decimal TaxPercent, decimal CessPercent)> items, bool applyRoundOff, bool pricesIncludeTax)
    {
        decimal taxable = 0, tax = 0, cess = 0, total = 0;
        foreach (var (qty, rate, taxPct, cessPct) in items)
        {
            var gross = qty * rate;
            var t = (pricesIncludeTax && taxPct > 0) ? gross / (1 + taxPct / 100m) : gross;
            var tx = (t * taxPct) / 100m;
            var cs = (t * cessPct) / 100m;
            taxable += t;
            tax += tx;
            cess += cs;
            total += t + tx + cs;
        }
        var roundOff = applyRoundOff ? CalculateRoundOff(total) : 0m;
        return new PurchaseTotalsResult(taxable, tax, cess, total, roundOff, total + roundOff);
    }

    private static decimal CalculateRoundOff(decimal total)
    {
        var rounded = Math.Round(total, MidpointRounding.AwayFromZero);
        return Math.Round((rounded - total) * 100m, MidpointRounding.AwayFromZero) / 100m;
    }
}

public record PurchaseTotalsResult(decimal Taxable, decimal Tax, decimal Cess, decimal Total, decimal RoundOff, decimal FinalTotal);