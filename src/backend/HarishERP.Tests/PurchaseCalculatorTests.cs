using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class PurchaseCalculatorTests
{
    [Fact]
    public void MatchesJsExample()
    {
        // 2 items: 10 x 100 @ 18% ; 5 x 200 @ 5% (tax-exclusive)
        var items = new[] { (10m, 100m, 18m, 0m), (5m, 200m, 5m, 0m) };
        var r = PurchaseCalculator.Compute(items, applyRoundOff: false, pricesIncludeTax: false);
        Assert.Equal(2000m, r.Taxable);
        Assert.Equal(180m + 50m, r.Tax);
        Assert.Equal(2230m, r.FinalTotal);
    }

    [Fact]
    public void TaxInclusive()
    {
        // 10 x 118 inclusive @18% => taxable 1000, tax 180
        var items = new[] { (10m, 118m, 18m, 0m) };
        var r = PurchaseCalculator.Compute(items, false, true);
        Assert.Equal(1000m, Math.Round(r.Taxable, 2));
        Assert.Equal(180m, Math.Round(r.Tax, 2));
    }
}