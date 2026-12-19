using HarishERP.Api.Services;
using HarishERP.Domain.Entities;

namespace HarishERP.Tests;

public class PayrollStatutoryTests
{
    [Fact]
    public void Calculate_UsesConfiguredRatesCeilingsAndFlatAmounts()
    {
        var employee = new Employee { MonthlySalary = 20000 };
        var rules = new List<StatutoryRule>
        {
            new() { Code = "PF_EMPLOYEE", Name = "PF employee", Rate = 12, Ceiling = 15000, Active = true },
            new() { Code = "PF_EMPLOYER", Name = "PF employer", Rate = 12, Ceiling = 15000, Active = true },
            new() { Code = "ESI_EMPLOYEE", Name = "ESI employee", Rate = 0.75m, Ceiling = 21000, Active = true },
            new() { Code = "ESI_EMPLOYER", Name = "ESI employer", Rate = 3.25m, Ceiling = 21000, Active = true },
            new() { Code = "PT", Name = "Professional tax", FlatAmount = 200, Active = true },
            new() { Code = "LWF", Name = "Labour welfare fund", FlatAmount = 20, Active = true }
        };

        var result = PayrollStatutoryCalculator.Calculate(employee, rules);

        Assert.Equal(20000m, result.Gross);
        Assert.Equal(1800m, result.PfEmployee);   // 12% of the 15,000 ceiling
        Assert.Equal(1800m, result.PfEmployer);
        Assert.Equal(150m, result.EsiEmployee);   // 0.75% of 20,000
        Assert.Equal(650m, result.EsiEmployer);   // 3.25% of 20,000
        Assert.Equal(200m, result.ProfessionalTax);
        Assert.Equal(0m, result.Tds);
        Assert.Equal(20m, result.OtherDeductions);
        Assert.Equal(2170m, result.Deductions);
        Assert.Equal(17830m, result.Net);
        Assert.Contains("PF_EMPLOYEE", result.BreakdownJson);
    }

    [Fact]
    public void Calculate_SkipsEsiAboveCeiling_AndAppliesTdsThreshold()
    {
        var employee = new Employee { MonthlySalary = 50000 };
        var rules = new List<StatutoryRule>
        {
            new() { Code = "ESI_EMPLOYEE", Name = "ESI employee", Rate = 0.75m, Ceiling = 21000, Active = true },
            new() { Code = "TDS", Name = "TDS", Rate = 10, Threshold = 500000, Active = true }
        };

        var result = PayrollStatutoryCalculator.Calculate(employee, rules);

        Assert.Equal(0m, result.EsiEmployee);
        Assert.Equal(0m, result.EsiEmployer);
        Assert.Equal(833.33m, result.Tds); // 600,000 annual gross, 100,000 taxable at 10% = 10,000 / 12
        Assert.Equal(49166.67m, result.Net);
    }
}
