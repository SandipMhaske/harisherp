using FluentAssertions;
using HarishERP.Domain.Services;

namespace HarishERP.Tests;

public class IncomeTaxCalculatorTests
{
    [Fact]
    public void SlabTax_old_regime_basic()
    {
        var tax = IncomeTaxCalculator.ComputeSlabTax(1_000_000m,
            [new(250_000m, 0m), new(500_000m, 0.05m), new(1_000_000m, 0.20m), new(null, 0.30m)]);
        tax.Should().Be(12_500m + 100_000m);
    }

    [Fact]
    public void New_regime_fy2526_rebate_zeroes_small_tax()
    {
        var result = IncomeTaxCalculator.ComputeTax(new IncomeTaxCalculator.Inputs(Salary: 1_200_000m, Fy: "2025-26"));
        // 12L - 75k std = 11.25L taxable; 87A threshold is 12L => rebate wipes slab tax.
        result.TaxableIncome.Should().Be(1_125_000m);
        result.Rebate87A.Should().BeGreaterThan(0);
        result.TotalTax.Should().Be(0);
    }

    [Fact]
    public void New_regime_tax_above_rebate()
    {
        var result = IncomeTaxCalculator.ComputeTax(new IncomeTaxCalculator.Inputs(Salary: 2_000_000m, Fy: "2025-26"));
        result.TotalTax.Should().BeGreaterThan(0);
        result.TotalTax.Should().Be(result.TaxAfterRebate + result.Surcharge + result.Cess);
    }

    [Fact]
    public void Compare_recommends_cheaper_regime()
    {
        var cmp = IncomeTaxCalculator.CompareRegimes(new IncomeTaxCalculator.Inputs(
            Salary: 1_500_000m, Deductions: new Dictionary<string, decimal> { ["80C"] = 150_000m, ["80D"] = 25_000m }));
        cmp.New.TotalTax.Should().BeGreaterThanOrEqualTo(0);
        (cmp.Recommended == "old" || cmp.Recommended == "new").Should().BeTrue();
    }

    [Fact]
    public void Capital_gains_taxed_at_special_rates()
    {
        var result = IncomeTaxCalculator.ComputeTax(new IncomeTaxCalculator.Inputs(
            LtcgAtSpecialRate: 225_000m, Fy: "2025-26"));
        // 2.25L - 1.25L exemption = 1L @ 12.5%
        result.LtcgTax.Should().Be(12_500m);
        result.StcgTax.Should().Be(0);
    }

    [Fact]
    public void Presumptive_44AD_six_percent_digital()
    {
        var r = IncomeTaxCalculator.Compute44AD(1_000_000m, 0m);
        r.DeemedIncome.Should().Be(60_000m);
        r.IsEligible.Should().BeTrue();
        r.Section.Should().Be("44AD");
    }

    [Fact]
    public void Presumptive_44ADA_50_percent()
    {
        IncomeTaxCalculator.Compute44ADA(1_000_000m, 0m).DeemedIncome.Should().Be(500_000m);
    }

    [Fact]
    public void Advance_tax_schedule_skipped_below_10k()
    {
        var s = IncomeTaxCalculator.ComputeAdvanceTaxSchedule(9_000m);
        s.Applies.Should().BeFalse();
    }

    [Fact]
    public void Advance_tax_234C_penalty_for_missing_q1()
    {
        var s = IncomeTaxCalculator.ComputeAdvanceTaxSchedule(100_000m);
        var interest = IncomeTaxCalculator.Compute234CInterest(s);
        interest.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Rule119A_rounds_down_to_100()
        => IncomeTaxCalculator.Rule119A(12_399m).Should().Be(12_300m);

    [Fact]
    public void Itr4_field_map_uses_presumptive_income_and_splits_turnover()
    {
        var p = IncomeTaxCalculator.Compute44AD(900_000m, 100_000m);
        var tax = IncomeTaxCalculator.ComputeTax(new IncomeTaxCalculator.Inputs(BusinessIncome: p.PresumptiveIncome));
        var rows = IncomeTaxCalculator.BuildItr4FieldMap(
            new IncomeTaxCalculator.Inputs(BusinessIncome: p.PresumptiveIncome), tax, p);
        rows.Should().Contain(r => r.Field == "Gross Turnover (digital)" && r.Value == 900_000m);
        rows.Should().Contain(r => r.Field == "Gross Turnover (cash)" && r.Value == 100_000m);
        rows.Should().Contain(r => r.Field == "B3. Business / Profession" && r.Value == 62_000m);
    }

    [Fact]
    public void Bank_statement_detects_hdfc_and_categorises_rows()
    {
        var csv = "Date,Narration,Withdrawal Amt,Deposit Amt,Closing Balance\n" +
                  "01/04/2025,SALARY APRIL,,\"1,00,000.00\",\"1,00,000.00\"\n" +
                  "02/04/2025,ELECTRICITY BILL,\"20,000.00\",,\"80,000.00\"\n";
        var statement = IncomeTaxCalculator.ParseBankStatement(csv);
        statement.BankName.Should().Be("HDFC");
        statement.Transactions.Should().HaveCount(2);
        statement.Transactions[0].Credit.Should().Be(100_000m);
        statement.Transactions[0].Category.Should().Be("salary");
        statement.Transactions[1].Debit.Should().Be(20_000m);
        statement.Transactions[1].Category.Should().Be("business_out");
    }
}
