using System.Text.Json;
using HarishERP.Domain.Entities;

namespace HarishERP.Api.Services;

/// <summary>
/// Configurable Indian statutory deductions. Rates come from the StatutoryRule master (DB),
/// not hard-coded law. This is a calculation aid, not a signed statutory filing.
/// Codes: PF_EMPLOYEE, PF_EMPLOYER, ESI_EMPLOYEE, ESI_EMPLOYER, PT, TDS, LWF.
/// </summary>
public static class PayrollStatutoryCalculator
{
    public sealed record Result(
        decimal Gross, decimal PfEmployee, decimal PfEmployer, decimal EsiEmployee, decimal EsiEmployer,
        decimal ProfessionalTax, decimal Tds, decimal OtherDeductions, decimal Deductions, decimal Net,
        string BreakdownJson);

    public static Result Calculate(Employee employee, IEnumerable<StatutoryRule> rules)
    {
        var today = DateTime.UtcNow.Date;
        var active = rules.Where(r => r.Active && (r.EffectiveFrom == null || r.EffectiveFrom.Value.Date <= today)).ToList();
        var gross = Math.Max(0, employee.MonthlySalary);

        var pfEmployeeRate = Rate(active, "PF_EMPLOYEE", "PF Employee", "PF");
        var pfEmployerRate = Rate(active, "PF_EMPLOYER", "PF Employer");
        var esiEmployeeRate = Rate(active, "ESI_EMPLOYEE", "ESI Employee", "ESI");
        var esiEmployerRate = Rate(active, "ESI_EMPLOYER", "ESI Employer");
        var pt = Flat(active, "PT", "Professional Tax");
        var tdsRate = Rate(active, "TDS", "TDS");
        var lwf = Flat(active, "LWF", "Labour Welfare", "LWF");

        var pfCeiling = Ceiling(active, "PF_EMPLOYEE", "PF") ?? Ceiling(active, "PF_EMPLOYER", "PF Employer");
        var pfBase = pfCeiling is > 0 ? Math.Min(gross, pfCeiling.Value) : gross;
        var pfEmployee = Money(pfBase * pfEmployeeRate / 100m);
        var pfEmployer = Money(pfBase * pfEmployerRate / 100m);

        var esiCeiling = Ceiling(active, "ESI_EMPLOYEE", "ESI Employee", "ESI");
        var esiEmployee = esiCeiling is > 0 && gross > esiCeiling.Value ? 0 : Money(gross * esiEmployeeRate / 100m);
        var esiEmployer = esiCeiling is > 0 && gross > esiCeiling.Value ? 0 : Money(gross * esiEmployerRate / 100m);

        var tdsThreshold = Threshold(active, "TDS", "TDS");
        var annualGross = gross * 12m;
        var taxable = tdsThreshold is > 0 ? Math.Max(0, annualGross - tdsThreshold.Value) : annualGross;
        var tds = Money(taxable * tdsRate / 100m / 12m);

        var other = lwf;
        var deductions = Money(pfEmployee + esiEmployee + pt + tds + other);
        var net = Money(gross - deductions);

        var lines = new List<object>
        {
            new { code = "GROSS", name = "Gross earnings", amount = gross },
            new { code = "PF_EMPLOYEE", name = "Provident fund (employee)", amount = pfEmployee },
            new { code = "ESI_EMPLOYEE", name = "ESI (employee)", amount = esiEmployee },
            new { code = "PT", name = "Professional tax", amount = pt },
            new { code = "TDS", name = "TDS", amount = tds },
            new { code = "LWF", name = "Labour welfare fund", amount = other },
            new { code = "NET", name = "Net payable", amount = net }
        };

        return new Result(gross, pfEmployee, pfEmployer, esiEmployee, esiEmployer, pt, tds, other,
            deductions, net, JsonSerializer.Serialize(new { gross, pfEmployee, pfEmployer, esiEmployee, esiEmployer, professionalTax = pt, tds, otherDeductions = other, deductions, net, lines }));
    }

    private static decimal Rate(List<StatutoryRule> rules, string code, params string[] names)
    {
        var rule = rules.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))
            ?? rules.FirstOrDefault(r => names.Any(n => r.Name.Contains(n, StringComparison.OrdinalIgnoreCase)));
        if (rule is null) return 0;
        if (rule.Rate > 0) return rule.Rate;
        return decimal.TryParse(rule.Value, out var parsed) ? parsed : 0;
    }

    private static decimal Flat(List<StatutoryRule> rules, string code, params string[] names)
    {
        var rule = rules.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))
            ?? rules.FirstOrDefault(r => names.Any(n => r.Name.Contains(n, StringComparison.OrdinalIgnoreCase)));
        if (rule is null) return 0;
        if (rule.FlatAmount > 0) return Money(rule.FlatAmount);
        return decimal.TryParse(rule.Value, out var parsed) ? Money(parsed) : 0;
    }

    private static decimal? Ceiling(List<StatutoryRule> rules, string code, params string[] names)
    {
        var rule = rules.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))
            ?? rules.FirstOrDefault(r => names.Any(n => r.Name.Contains(n, StringComparison.OrdinalIgnoreCase)));
        return rule?.Ceiling is > 0 ? rule.Ceiling : null;
    }

    private static decimal? Threshold(List<StatutoryRule> rules, string code, params string[] names)
    {
        var rule = rules.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))
            ?? rules.FirstOrDefault(r => names.Any(n => r.Name.Contains(n, StringComparison.OrdinalIgnoreCase)));
        return rule?.Threshold is > 0 ? rule.Threshold : null;
    }

    private static decimal Money(decimal value) => Math.Round(value, 2);
}
