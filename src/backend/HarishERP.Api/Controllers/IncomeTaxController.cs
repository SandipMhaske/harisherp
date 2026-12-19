using HarishERP.Api.Authorization;
using HarishERP.Domain.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/tax/income")]
[Authorize]
[RequirePermission("report.view")]
[RequireModule("reports")]
public sealed class IncomeTaxController : ControllerBase
{
    /// <summary>Legacy `itr.js computeTax`: FY 2025-26 slabs, 87A, surcharge + cess.</summary>
    [HttpPost("compute")]
    public ActionResult<object> Compute([FromBody] IncomeTaxRequest req)
        => Ok(IncomeTaxCalculator.ComputeTax(req.ToInputs()));

    /// <summary>Legacy `compareRegimes`: runs both regimes and recommends the cheaper one.</summary>
    [HttpPost("compare")]
    public ActionResult<object> Compare([FromBody] IncomeTaxRequest req)
        => Ok(IncomeTaxCalculator.CompareRegimes(req.ToInputs()));

    /// <summary>Legacy `buildITR4FieldMap`: ITR-4 Sugam field map, including presumptive section.</summary>
    [HttpPost("itr4-field-map")]
    public ActionResult<object> Itr4FieldMap([FromBody] IncomeTaxRequest req)
    {
        var inputs = req.ToInputs();
        var presumptive = req.PresumptiveSection?.Trim().ToUpperInvariant() switch
        {
            "44AD" => IncomeTaxCalculator.Compute44AD(req.DigitalReceipts, req.CashReceipts, req.DeclaredIncome),
            "44ADA" => IncomeTaxCalculator.Compute44ADA(req.DigitalReceipts, req.CashReceipts, req.DeclaredIncome),
            "44AE" => IncomeTaxCalculator.Compute44AE(req.HeavyVehicleMonths, req.HeavyVehicleTonnage,
                req.LightVehicleMonths, req.DeclaredIncome),
            _ => null
        };
        if (presumptive is not null)
            inputs = inputs with { BusinessIncome = presumptive.PresumptiveIncome };
        var tax = IncomeTaxCalculator.ComputeTax(inputs);
        return Ok(new
        {
            presumptive,
            tax,
            rows = IncomeTaxCalculator.BuildItr4FieldMap(inputs, tax, presumptive, req.Deductions)
        });
    }

    /// <summary>Legacy `parseBankStatement`: detect SBI/HDFC/ICICI/Axis/Kotak/PNB/Yes or generic CSV.</summary>
    [HttpPost("bank-statement")]
    public ActionResult<object> BankStatement([FromBody] BankStatementRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Csv)) return BadRequest(new { error = "Paste or upload a CSV bank statement" });
        try { return Ok(IncomeTaxCalculator.ParseBankStatement(req.Csv)); }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }
}

public sealed class BankStatementRequest
{
    public string? Csv { get; set; }
}

public sealed class IncomeTaxRequest
{
    public decimal Salary { get; set; }
    public decimal BusinessIncome { get; set; }
    public decimal HousePropertyIncome { get; set; }
    public decimal OtherSources { get; set; }
    public decimal StcgAtSpecialRate { get; set; }
    public decimal LtcgAtSpecialRate { get; set; }
    public Dictionary<string, decimal>? Deductions { get; set; }
    public string? Regime { get; set; }
    public string? Fy { get; set; }
    public int Age { get; set; }
    public bool SelfSenior { get; set; }
    public bool ParentsSenior { get; set; }
    public bool IsGovtEmployee { get; set; }
    public string? PresumptiveSection { get; set; }
    public decimal DigitalReceipts { get; set; }
    public decimal CashReceipts { get; set; }
    public decimal? DeclaredIncome { get; set; }
    public decimal HeavyVehicleMonths { get; set; }
    public decimal HeavyVehicleTonnage { get; set; }
    public decimal LightVehicleMonths { get; set; }

    public IncomeTaxCalculator.Inputs ToInputs() => new(
        Salary, BusinessIncome, HousePropertyIncome, OtherSources,
        StcgAtSpecialRate, LtcgAtSpecialRate, Deductions,
        string.IsNullOrWhiteSpace(Regime) ? "new" : Regime,
        string.IsNullOrWhiteSpace(Fy) ? IncomeTaxCalculator.CurrentFy : Fy,
        Age, SelfSenior, ParentsSenior, IsGovtEmployee);
}
