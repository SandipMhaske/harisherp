using System.Text.RegularExpressions;

namespace HarishERP.Domain.Services;

/// <summary>
/// Port of legacy `src/utils/itr.js` (FY 2025-26). Pure math, India-only.
/// Tax law changes every Budget — constants are isolated here for a CA to audit.
/// </summary>
public static class IncomeTaxCalculator
{
    public const string CurrentFy = "2025-26";

    public sealed record Slab(decimal? Upto, decimal Rate);
    public sealed record Inputs(
        decimal Salary = 0,
        decimal BusinessIncome = 0,
        decimal HousePropertyIncome = 0,
        decimal OtherSources = 0,
        decimal StcgAtSpecialRate = 0,
        decimal LtcgAtSpecialRate = 0,
        IReadOnlyDictionary<string, decimal>? Deductions = null,
        string Regime = "new",
        string Fy = CurrentFy,
        int Age = 0,
        bool SelfSenior = false,
        bool ParentsSenior = false,
        bool IsGovtEmployee = false);

    public sealed record Result(
        string Fy, string Regime,
        decimal GrossTotalIncome, decimal SalaryAfterStd, decimal StandardDeduction,
        decimal AllowedDeductions, decimal TaxableIncome,
        decimal SlabTax, decimal StcgTax, decimal LtcgTax, decimal SpecialRateTax,
        decimal TaxBeforeRebate, decimal Rebate87A, decimal TaxAfterRebate,
        decimal Surcharge, decimal Cess, decimal TotalTax);

    public sealed record CompareResult(Result Old, Result New, decimal Savings, string Recommended);

    private static decimal R2(decimal v) => Math.Round(v * 100m, MidpointRounding.AwayFromZero) / 100m;

    private static readonly Slab[] OldRegimeSlabs =
    [
        new(250_000m, 0m), new(500_000m, 0.05m), new(1_000_000m, 0.20m), new(null, 0.30m)
    ];

    private static readonly Slab[] OldRegimeSlabsSenior =
    [
        new(300_000m, 0m), new(500_000m, 0.05m), new(1_000_000m, 0.20m), new(null, 0.30m)
    ];

    private static readonly Slab[] OldRegimeSlabsSuperSenior =
    [
        new(500_000m, 0m), new(1_000_000m, 0.20m), new(null, 0.30m)
    ];

    private static readonly Slab[] NewRegimeSlabsFy202425 =
    [
        new(300_000m, 0m), new(700_000m, 0.05m), new(1_000_000m, 0.10m),
        new(1_200_000m, 0.15m), new(1_500_000m, 0.20m), new(null, 0.30m)
    ];

    private static readonly Slab[] NewRegimeSlabsFy202526 =
    [
        new(400_000m, 0m), new(800_000m, 0.05m), new(1_200_000m, 0.10m),
        new(1_600_000m, 0.15m), new(2_000_000m, 0.20m), new(2_400_000m, 0.25m), new(null, 0.30m)
    ];

    private static readonly Dictionary<string, decimal?> DeductionCaps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["80C"] = 150_000m, ["80CCD1B"] = 50_000m, ["80D"] = 100_000m,
        ["80TTA"] = 10_000m, ["80TTB"] = 50_000m, ["80E"] = null, ["80G"] = null,
        ["80GG"] = 60_000m, ["80DDB"] = 100_000m, ["80U"] = 125_000m, ["24b"] = 200_000m
    };

    public static Slab[] GetOldRegimeSlabs(int age) =>
        age >= 80 ? OldRegimeSlabsSuperSenior : age >= 60 ? OldRegimeSlabsSenior : OldRegimeSlabs;

    public static Slab[] GetNewRegimeSlabs(string? fy) =>
        fy == CurrentFy ? NewRegimeSlabsFy202526 : NewRegimeSlabsFy202425;

    public static (decimal Threshold, decimal Cap) Get87AConfig(string regime, string? fy) =>
        regime == "old" ? (500_000m, 12_500m) : fy == CurrentFy ? (1_200_000m, 60_000m) : (700_000m, 25_000m);

    public static (decimal StcgRate, decimal LtcgRate, decimal LtcgExemption) GetCapitalGainsConfig(string? fy) =>
        (0.20m, 0.125m, 125_000m);

    public static decimal EffectiveDeductionCap(string section, bool selfSenior = false, bool parentsSenior = false)
    {
        var s = section.ToUpperInvariant();
        if (s == "80D")
            return (selfSenior ? 50_000m : 25_000m) + (parentsSenior ? 50_000m : 25_000m);
        if (s == "80DDB") return selfSenior ? 100_000m : 40_000m;
        return DeductionCaps.TryGetValue(section, out var cap) ? cap ?? decimal.MaxValue : decimal.MaxValue;
    }

    public static decimal ComputeSlabTax(decimal taxableIncome, IEnumerable<Slab> slabs)
    {
        if (taxableIncome <= 0) return 0;
        var remaining = taxableIncome;
        var lower = 0m;
        var tax = 0m;
        foreach (var slab in slabs)
        {
            var width = (slab.Upto ?? remaining) - lower;
            var slice = Math.Min(remaining, width);
            if (slice <= 0) break;
            tax += slice * slab.Rate;
            remaining -= slice;
            lower = slab.Upto ?? lower + width;
            if (remaining <= 0) break;
        }
        return R2(tax);
    }

    public static decimal ComputeSurcharge(decimal tax, decimal totalIncome, string regime, decimal specialRateTax = 0)
    {
        if (totalIncome <= 5_000_000m) return 0;
        var raw = ComputeSurchargeInner(tax, totalIncome, regime, specialRateTax);
        var thresholds = new[] { 50_000_000m, 20_000_000m, 10_000_000m, 5_000_000m };
        var applicable = thresholds.FirstOrDefault(t => totalIncome > t);
        if (applicable == 0) return R2(raw);
        var atThreshold = applicable == 5_000_000m ? 0 : ComputeSurchargeInner(tax, applicable - 1, regime, specialRateTax);
        var extraIncome = totalIncome - applicable;
        var extraBurden = raw - atThreshold;
        return extraBurden > extraIncome ? R2(Math.Max(0, atThreshold + extraIncome)) : R2(raw);
    }

    private static decimal ComputeSurchargeInner(decimal tax, decimal totalIncome, string regime, decimal specialRateTax)
    {
        if (totalIncome <= 5_000_000m) return 0;
        var tier = totalIncome <= 10_000_000m ? 0.10m
            : totalIncome <= 20_000_000m ? 0.15m
            : totalIncome <= 50_000_000m ? 0.25m
            : regime == "new" ? 0.25m : 0.37m;
        var special = Math.Max(0, specialRateTax);
        var regular = Math.Max(0, tax - special);
        return regular * tier + special * Math.Min(tier, 0.15m);
    }

    public static decimal ComputeRebate87A(decimal totalIncome, decimal tax, string regime, string? fy)
    {
        var (threshold, cap) = Get87AConfig(regime, fy);
        return totalIncome <= threshold ? Math.Min(tax, cap) : 0;
    }

    public static decimal ComputeCess(decimal taxAfterRebateAndSurcharge) =>
        R2(Math.Max(0, taxAfterRebateAndSurcharge) * 0.04m);

    public static decimal StandardDeduction(string regime) => regime == "new" ? 75_000m : 50_000m;

    public static decimal ComputeAllowedDeductions(IReadOnlyDictionary<string, decimal>? userDeductions,
        string regime, decimal salary, bool selfSenior, bool parentsSenior, bool isGovtEmployee)
    {
        userDeductions ??= new Dictionary<string, decimal>();
        decimal Get(string key) => userDeductions.TryGetValue(key, out var v) ? Math.Max(0, v) : 0;

        var nps2Cap = Math.Max(0, salary) * (isGovtEmployee ? 0.14m : 0.10m);
        var allowedNps2 = Math.Min(Get("80CCD2"), nps2Cap);
        if (regime == "new") return R2(allowedNps2);

        var total = 0m;
        foreach (var section in DeductionCaps.Keys)
            total += Math.Min(Get(section), EffectiveDeductionCap(section, selfSenior, parentsSenior));
        total += allowedNps2;
        return R2(total);
    }

    public static Result ComputeTax(Inputs inputs)
    {
        var regime = inputs.Regime == "old" ? "old" : "new";
        var stdDed = inputs.Salary > 0 ? Math.Min(inputs.Salary, StandardDeduction(regime)) : 0;
        var salaryAfterStd = Math.Max(0, inputs.Salary - stdDed);
        var gti = salaryAfterStd + inputs.BusinessIncome + inputs.HousePropertyIncome + inputs.OtherSources;

        var allowed = ComputeAllowedDeductions(inputs.Deductions, regime, inputs.Salary,
            inputs.SelfSenior, inputs.ParentsSenior, inputs.IsGovtEmployee);
        var taxable = Math.Max(0, gti - allowed);

        var slabs = regime == "new" ? GetNewRegimeSlabs(inputs.Fy) : GetOldRegimeSlabs(inputs.Age);
        var slabTax = ComputeSlabTax(taxable, slabs);

        var cg = GetCapitalGainsConfig(inputs.Fy);
        var stcgTax = R2(inputs.StcgAtSpecialRate * cg.StcgRate);
        var ltcgTaxable = Math.Max(0, inputs.LtcgAtSpecialRate - cg.LtcgExemption);
        var ltcgTax = R2(ltcgTaxable * cg.LtcgRate);
        var specialTax = stcgTax + ltcgTax;

        var taxBeforeRebate = slabTax + specialTax;
        var totalForRebate = taxable + inputs.StcgAtSpecialRate + inputs.LtcgAtSpecialRate;
        var rebate = ComputeRebate87A(totalForRebate, slabTax, regime, inputs.Fy);
        var afterRebate = Math.Max(0, taxBeforeRebate - rebate);

        var surcharge = ComputeSurcharge(afterRebate, totalForRebate, regime, specialTax);
        var cess = ComputeCess(afterRebate + surcharge);
        var totalTax = R2(afterRebate + surcharge + cess);

        return new Result(inputs.Fy, regime, R2(gti), R2(salaryAfterStd), R2(stdDed),
            R2(allowed), R2(taxable), R2(slabTax), R2(stcgTax), R2(ltcgTax), R2(specialTax),
            R2(taxBeforeRebate), R2(rebate), R2(afterRebate), R2(surcharge), R2(cess), totalTax);
    }

    public static CompareResult CompareRegimes(Inputs inputs)
    {
        var oldResult = ComputeTax(inputs with { Regime = "old" });
        var newResult = ComputeTax(inputs with { Regime = "new" });
        var savings = newResult.TotalTax - oldResult.TotalTax;
        return new CompareResult(oldResult, newResult, R2(Math.Abs(savings)), savings > 0.5m ? "old" : "new");
    }

    // ---- Presumptive taxation ----
    public sealed record PresumptiveResult(decimal Turnover, decimal DeemedIncome, decimal PresumptiveIncome,
        bool IsEligible, string Section, decimal Threshold, IReadOnlyList<string> Notes,
        decimal DigitalReceipts = 0, decimal CashReceipts = 0);

    public static PresumptiveResult Compute44AD(decimal digitalReceipts, decimal cashReceipts, decimal? declaredIncome = null)
    {
        var digital = Math.Max(0, digitalReceipts);
        var cash = Math.Max(0, cashReceipts);
        var turnover = digital + cash;
        var cashPct = turnover > 0 ? cash / turnover : 0;
        var threshold = cashPct <= 0.05m ? 30_000_000m : 20_000_000m;
        var notes = new List<string>();
        if (turnover > threshold)
            notes.Add($"Turnover of {turnover:N0} exceeds the 44AD limit of {threshold:N0}. Maintain regular books and file ITR-3 with a tax audit report (44AB).");
        if (cashPct > 0.05m && turnover <= 30_000_000m)
            notes.Add($"{cashPct * 100:0.0}% of turnover is cash — above the 5% threshold; the 3 crore limit does not apply.");
        var deemed = R2(digital * 0.06m + cash * 0.08m);
        var finalIncome = Math.Max(deemed, declaredIncome ?? 0);
        if (declaredIncome.HasValue && declaredIncome.Value < deemed)
            notes.Add("Declared income is below the presumptive minimum; full books and ITR-3 are required.");
        return new PresumptiveResult(R2(turnover), deemed, R2(finalIncome), turnover <= threshold, "44AD", threshold, notes, digital, cash);
    }

    public static PresumptiveResult Compute44ADA(decimal digitalReceipts, decimal cashReceipts, decimal? declaredIncome = null)
    {
        var digital = Math.Max(0, digitalReceipts);
        var cash = Math.Max(0, cashReceipts);
        var turnover = digital + cash;
        var cashPct = turnover > 0 ? cash / turnover : 0;
        var threshold = cashPct <= 0.05m ? 7_500_000m : 5_000_000m;
        var notes = new List<string>();
        if (turnover > threshold)
            notes.Add($"Gross receipts of {turnover:N0} exceed the 44ADA limit of {threshold:N0}. Full books, ITR-3 and audit (44AB) apply.");
        var deemed = R2(turnover * 0.50m);
        var finalIncome = Math.Max(deemed, declaredIncome ?? 0);
        if (declaredIncome.HasValue && declaredIncome.Value < deemed)
            notes.Add("Declared income is below 50% of gross receipts; full books are required.");
        return new PresumptiveResult(R2(turnover), deemed, R2(finalIncome), turnover <= threshold, "44ADA", threshold, notes, digital, cash);
    }

    public static PresumptiveResult Compute44AE(decimal heavyVehicleMonths, decimal heavyVehicleTonnage,
        decimal lightVehicleMonths, decimal? declaredIncome = null)
    {
        var hMonths = Math.Max(0, heavyVehicleMonths);
        var hTonnes = Math.Max(0, heavyVehicleTonnage);
        var lMonths = Math.Max(0, lightVehicleMonths);
        var heavy = R2(hMonths * hTonnes * 1000m);
        var light = R2(lMonths * 7500m);
        var deemed = R2(heavy + light);
        var finalIncome = Math.Max(deemed, declaredIncome ?? 0);
        var notes = new List<string>();
        var impliedFleet = (hMonths + lMonths) / 12m;
        var eligible = impliedFleet <= 10.0001m;
        if (!eligible)
            notes.Add($"Implied fleet of {impliedFleet:0.0} vehicles exceeds the 44AE cap of 10 goods carriages; regular books and 44AB audit apply.");
        if (declaredIncome.HasValue && declaredIncome.Value < deemed)
            notes.Add("Declared income is below the presumptive minimum; regular books and ITR-3 are required.");
        return new PresumptiveResult(R2(hMonths + lMonths), deemed, R2(finalIncome), eligible, "44AE", 10m, notes);
    }

    // ---- Advance tax, 234A/B/C ----
    public sealed record AdvanceRow(int Installment, DateOnly DueDate, decimal CumulativePct, string Label,
        decimal InstallmentDue, decimal CumulativeDue, decimal TotalPaidByDue, decimal Shortfall);

    public sealed record AdvanceSchedule(decimal NetLiability, bool Applies, string? Note, string Mode, string Fy,
        decimal TotalPaid, decimal TotalOutstanding, IReadOnlyList<AdvanceRow> Schedule);

    public static decimal Rule119A(decimal amount) => Math.Floor(Math.Max(0, amount) / 100m) * 100m;

    public static IReadOnlyList<(int Installment, DateOnly DueDate, decimal CumulativePct, string Label)> GetAdvanceTaxSchedule(string fy)
    {
        var startYear = ParseStartYear(fy);
        return
        [
            (1, new DateOnly(startYear, 6, 15), 0.15m, "By 15 June"),
            (2, new DateOnly(startYear, 9, 15), 0.45m, "By 15 Sept"),
            (3, new DateOnly(startYear, 12, 15), 0.75m, "By 15 Dec"),
            (4, new DateOnly(startYear + 1, 3, 15), 1.00m, "By 15 March")
        ];
    }

    public static AdvanceSchedule ComputeAdvanceTaxSchedule(decimal totalTax, decimal tdsAlreadyDeducted = 0,
        IReadOnlyList<(DateOnly Date, decimal Amount)>? paid = null, string mode = "regular", string fy = CurrentFy)
    {
        paid ??= Array.Empty<(DateOnly, decimal)>();
        var net = Math.Max(0, totalTax - tdsAlreadyDeducted);
        if (net < 10_000m)
            return new AdvanceSchedule(net, false, "Net liability (after TDS) is below 10,000 — no advance tax required.",
                mode, fy, 0, 0, Array.Empty<AdvanceRow>());

        var schedule = GetAdvanceTaxSchedule(fy);
        var rows = new List<AdvanceRow>();
        var presumptive = mode == "presumptive";
        foreach (var row in schedule)
        {
            if (presumptive && row.Installment != 4) continue;
            var cumulativeDue = R2(net * row.CumulativePct);
            var paidByDue = paid.Where(p => p.Date <= row.DueDate).Sum(p => p.Amount);
            var prev = presumptive ? 0 : schedule.Where(s => s.Installment < row.Installment).Max(s => (decimal?)s.CumulativePct) ?? 0;
            rows.Add(new AdvanceRow(row.Installment, row.DueDate, row.CumulativePct, row.Label,
                R2(net * (row.CumulativePct - prev)), cumulativeDue, R2(paidByDue), R2(Math.Max(0, cumulativeDue - paidByDue))));
        }
        var totalPaid = paid.Sum(p => p.Amount);
        return new AdvanceSchedule(net, true, null, mode, fy, R2(totalPaid),
            R2(Math.Max(0, net - totalPaid)), rows);
    }

    public static decimal Compute234CInterest(AdvanceSchedule schedule)
    {
        if (!schedule.Applies || schedule.Schedule.Count == 0) return 0;
        var net = schedule.NetLiability;
        if (schedule.Mode == "presumptive" || schedule.Schedule.Count == 1)
        {
            var shortfall = Rule119A(net - schedule.Schedule[0].TotalPaidByDue);
            return R2(shortfall * 0.01m);
        }
        var rows = schedule.Schedule;
        var interest = 0m;
        if (rows[0].TotalPaidByDue < 0.12m * net)
            interest += Rule119A(net * 0.15m - rows[0].TotalPaidByDue) * 0.03m;
        if (rows[1].TotalPaidByDue < 0.36m * net)
            interest += Rule119A(net * 0.45m - rows[1].TotalPaidByDue) * 0.03m;
        interest += Rule119A(net * 0.75m - rows[2].TotalPaidByDue) * 0.03m;
        interest += Rule119A(net - rows[3].TotalPaidByDue) * 0.01m;
        return R2(interest);
    }

    public static decimal Compute234AInterest(decimal netTaxPayable, decimal taxPaid, DateOnly? filingDate,
        DateOnly? dueDate = null, string fy = CurrentFy)
    {
        var outstanding = Math.Max(0, netTaxPayable - taxPaid);
        if (outstanding <= 0) return 0;
        var due = dueDate ?? new DateOnly(ParseStartYear(fy) + 1, 7, 31);
        var filed = filingDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (filed <= due) return 0;
        var months = Math.Max(1, MonthDiff(due, filed));
        return R2(Rule119A(outstanding) * 0.01m * months);
    }

    public static decimal Compute234BInterest(AdvanceSchedule schedule, DateOnly? assessmentPaymentDate = null, string? fy = null)
    {
        if (!schedule.Applies) return 0;
        if (schedule.TotalPaid >= 0.9m * schedule.NetLiability) return 0;
        var shortfall = Rule119A(schedule.NetLiability - schedule.TotalPaid);
        var startYear = ParseStartYear(fy ?? schedule.Fy);
        var fyEnd = new DateOnly(startYear + 1, 4, 1);
        var payDate = assessmentPaymentDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (payDate <= fyEnd) return 0;
        var months = Math.Max(1, MonthDiff(fyEnd, payDate));
        return R2(shortfall * 0.01m * months);
    }

    private static int MonthDiff(DateOnly from, DateOnly to)
    {
        var months = (to.Year - from.Year) * 12 + (to.Month - from.Month);
        if (to.Day > from.Day) months++;
        return months;
    }

    private static int ParseStartYear(string? fy)
    {
        var text = (fy ?? CurrentFy).Split('-')[0];
        return int.TryParse(text, out var year) ? year : 2025;
    }

    // ---- Bank statement auto-categorisation (legacy AUTO_CATEGORY_RULES) ----
    private static readonly (string Pattern, string Category)[] AutoRules =
    [
        (@"\bsalary|sal\b|payroll", "salary"),
        (@"\bint\b|interest|savings interest|sb\s*int", "interest"),
        (@"\brent\b|rental", "rent_received"),
        (@"\bsip\b|mutual fund|elss|mf\b", "investment"),
        (@"\bppf|nps\b", "investment"),
        (@"\blic\b|life insurance", "deduction_80C"),
        (@"health insurance|mediclaim", "deduction_80D"),
        (@"\bgst\b|cgst|sgst|igst", "gst_paid"),
        (@"\bemi\b|home loan|housing loan", "business_out"),
        (@"\brent paid|office rent", "business_out"),
        (@"electric|utility|broadband|internet|telephone", "business_out"),
        (@"aws|amazon web|azure|google cloud|adobe|figma", "business_out"),
        (@"amazon|flipkart|swiggy|zomato", "personal"),
        (@"\batm|cash withdrawal", "personal"),
        (@"\bimps|neft|rtgs|upi", "transfer")
    ];

    public static string AutoCategorize(string? description)
    {
        var text = description ?? "";
        foreach (var (pattern, category) in AutoRules)
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)) return category;
        return "transfer";
    }

    // ---- ITR-4 Sugam field map (legacy `buildITR4FieldMap`) ----
    public sealed record Itr4Row(string Section, string Field, decimal? Value, string? Text,
        string? Note = null, bool Bold = false, bool Big = false);

    public static IReadOnlyList<Itr4Row> BuildItr4FieldMap(Inputs inputs, Result tax,
        PresumptiveResult? presumptive = null, IReadOnlyDictionary<string, decimal>? deductions = null)
    {
        var rows = new List<Itr4Row>();
        void Add(string section, string field, decimal? value = null, string? text = null,
            string? note = null, bool bold = false, bool big = false)
            => rows.Add(new Itr4Row(section, field, value, text, note, bold, big));
        decimal Ded(string key) => deductions is not null && deductions.TryGetValue(key, out var v) ? v : 0m;

        const string partA = "Part A - General";
        Add(partA, "PAN", text: "", note: "Fill from your profile");
        Add(partA, "Filing Status", text: "Filed under 139(1) - before due date");
        Add(partA, "Aadhaar", text: "", note: "Must be linked");

        const string nature = "Part A - Nature of Business";
        if (presumptive?.Section == "44AD")
        {
            Add(nature, "Section 44AD (Trading / Retail / Manufacturing)", text: "Yes");
            Add(nature, "Gross Turnover (digital)", presumptive.DigitalReceipts);
            Add(nature, "Gross Turnover (cash)", presumptive.CashReceipts);
        }
        else if (presumptive?.Section == "44ADA")
        {
            Add(nature, "Section 44ADA (Profession)", text: "Yes");
            Add(nature, "Gross Receipts", presumptive.Turnover);
        }
        else if (presumptive?.Section == "44AE")
        {
            Add(nature, "Section 44AE (Transport)", text: "Yes");
        }

        const string income = "B - Income";
        var salary = inputs.Salary;
        var std = tax.StandardDeduction;
        Add(income, "B1. Salary (gross)", salary, note: salary > 0 ? "From Form 16" : null);
        if (std != 0) Add(income, "  Less: Standard Deduction", -std);
        Add(income, "  Net Salary", Math.Max(0, salary - std));
        Add(income, "B2. House Property (net)", inputs.HousePropertyIncome);
        Add(income, "B3. Business / Profession", presumptive?.PresumptiveIncome ?? inputs.BusinessIncome,
            note: presumptive is not null ? $"Presumptive @ {presumptive.Section}" : "From books");
        Add(income, "B4. Other Sources", inputs.OtherSources);
        Add(income, "B5. Gross Total Income", tax.GrossTotalIncome, bold: true);

        const string ded = "C - Deductions (Chapter VI-A)";
        if (tax.Regime == "old")
        {
            Add(ded, "80C", Math.Min(150_000m, Ded("80C")));
            Add(ded, "80CCD(1B) - NPS", Math.Min(50_000m, Ded("80CCD1B")));
            Add(ded, "80D - Health Insurance", Math.Min(100_000m, Ded("80D")));
            Add(ded, "80TTA - Savings Interest", Math.Min(10_000m, Ded("80TTA")));
            Add(ded, "80E - Education Loan Interest", Ded("80E"));
            Add(ded, "80G - Donations", Ded("80G"));
            Add(ded, "  Total Chapter VI-A", tax.AllowedDeductions, bold: true);
        }
        else
        {
            Add(ded, "80CCD(2) - Employer NPS", Ded("80CCD2"), note: "Only deduction allowed under new regime");
        }

        const string calc = "D - Tax Computation";
        Add(calc, "D1. Taxable Income", tax.TaxableIncome, bold: true);
        Add(calc, "D2. Tax on Total Income (slab)", tax.SlabTax);
        if (tax.StcgTax != 0) Add(calc, "   + STCG (15%)", tax.StcgTax);
        if (tax.LtcgTax != 0) Add(calc, "   + LTCG (10%)", tax.LtcgTax);
        if (tax.Rebate87A != 0) Add(calc, "   - 87A Rebate", -tax.Rebate87A);
        if (tax.Surcharge != 0) Add(calc, "   + Surcharge", tax.Surcharge);
        Add(calc, "   + Health & Ed Cess (4%)", tax.Cess);
        Add(calc, "D3. TOTAL TAX PAYABLE", tax.TotalTax, bold: true, big: true);
        return rows;
    }

    // ---- Bank-statement CSV parser (legacy `parseBankStatement`) ----
    public sealed record BankTransaction(string Date, string Description, decimal Debit,
        decimal Credit, decimal Balance, string Category);
    public sealed record BankStatement(string BankName, IReadOnlyList<BankTransaction> Transactions);

    public static BankStatement ParseBankStatement(string csvText)
    {
        var rows = ParseCsv(csvText ?? "");
        if (rows.Count < 2) throw new ArgumentException("CSV must have a header row + at least one transaction");

        var headerIdx = 0;
        for (var i = 0; i < Math.Min(10, rows.Count); i++)
        {
            if (rows[i].Any(c => Regex.IsMatch(c, "date", RegexOptions.IgnoreCase)) &&
                rows[i].Any(c => Regex.IsMatch(c, "balance|amount", RegexOptions.IgnoreCase)))
            {
                headerIdx = i;
                break;
            }
        }

        var headers = rows[headerIdx];
        var (bank, dateCol, descCol, debitCol, creditCol, balanceCol) = DetectBank(headers);
        var transactions = new List<BankTransaction>();
        foreach (var row in rows.Skip(headerIdx + 1))
        {
            if (row.Count < 3 || !row.Any(c => !string.IsNullOrWhiteSpace(c))) continue;
            var date = Cell(row, dateCol);
            if (string.IsNullOrWhiteSpace(date)) continue;
            var description = Cell(row, descCol);
            transactions.Add(new BankTransaction(date.Trim(), description,
                ParseAmt(Cell(row, debitCol)), ParseAmt(Cell(row, creditCol)),
                ParseAmt(Cell(row, balanceCol)), AutoCategorize(description)));
        }
        return new BankStatement(bank, transactions);
    }

    private static (string Bank, int Date, int Desc, int Debit, int Credit, int Balance) DetectBank(List<string> h)
    {
        static int Find(List<string> headers, string pattern) =>
            headers.FindIndex(x => Regex.IsMatch(x.Trim(), pattern, RegexOptions.IgnoreCase));
        var generic = ("Generic", Find(h, "^Date$|Date"), Find(h, "Description|Narration|Particulars|Remarks"),
            Find(h, "Debit|Withdrawal|\\bDr\\b"), Find(h, "Credit|Deposit|\\bCr\\b"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Txn Date", RegexOptions.IgnoreCase)) &&
            h.Any(x => Regex.IsMatch(x, "Value Date", RegexOptions.IgnoreCase)))
            return ("SBI", Find(h, "Txn Date"), Find(h, "Description|Narration"),
                Find(h, "Debit"), Find(h, "Credit"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Narration", RegexOptions.IgnoreCase)) &&
            h.Any(x => Regex.IsMatch(x, "Withdrawal Amt", RegexOptions.IgnoreCase)))
            return ("HDFC", Find(h, "Date"), Find(h, "Narration"),
                Find(h, "Withdrawal Amt"), Find(h, "Deposit Amt"), Find(h, "Closing Balance|Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Transaction Remarks", RegexOptions.IgnoreCase)))
            return ("ICICI", Find(h, "Transaction Date|Value Date"), Find(h, "Transaction Remarks|Description"),
                Find(h, "Withdrawal Amount|Debit"), Find(h, "Deposit Amount|Credit"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Tran Date", RegexOptions.IgnoreCase)) &&
            h.Any(x => Regex.IsMatch(x, "Particulars", RegexOptions.IgnoreCase)))
            return ("Axis", Find(h, "Tran Date"), Find(h, "Particulars"),
                Find(h, "Debit"), Find(h, "Credit"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Chq/Ref No", RegexOptions.IgnoreCase)) ||
            h.Any(x => Regex.IsMatch(x, "Withdrawal\\(Dr\\)", RegexOptions.IgnoreCase)))
            return ("Kotak", Find(h, "Date"), Find(h, "Description|Narration"),
                Find(h, "Withdrawal|Debit"), Find(h, "Deposit|Credit"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Chq No", RegexOptions.IgnoreCase)) &&
            h.Any(x => Regex.IsMatch(x, "Narration", RegexOptions.IgnoreCase)))
            return ("PNB", Find(h, "Transaction Date|Date"), Find(h, "Narration"),
                Find(h, "Debit"), Find(h, "Credit"), Find(h, "Balance"));
        if (h.Any(x => Regex.IsMatch(x, "Chq No\\.|Instrument No", RegexOptions.IgnoreCase)) &&
            h.Any(x => Regex.IsMatch(x, "Value Date", RegexOptions.IgnoreCase)))
            return ("Yes Bank", Find(h, "Transaction Date|Value Date"), Find(h, "Description|Narration"),
                Find(h, "Debit"), Find(h, "Credit"), Find(h, "Balance"));
        return generic;
    }

    private static string Cell(List<string> row, int index) =>
        index >= 0 && index < row.Count ? row[index] : "";

    private static decimal ParseAmt(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var cleaned = new string(value.Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray());
        if (cleaned == "-") return 0;
        return decimal.TryParse(cleaned, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        foreach (var line in text.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var row = new List<string>();
            var cur = new System.Text.StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cur.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
            row.Add(cur.ToString().TrimEnd('\r'));
            rows.Add(row);
        }
        return rows;
    }
}
