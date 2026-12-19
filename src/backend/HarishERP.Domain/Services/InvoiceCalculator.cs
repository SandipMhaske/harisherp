using System.Globalization;

namespace HarishERP.Domain.Services;

public static class InvoiceCalculator
{
    private static readonly Dictionary<string, string> GstStateCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jammu and kashmir"] = "01", ["himachal pradesh"] = "02", ["punjab"] = "03",
        ["chandigarh"] = "04", ["uttarakhand"] = "05", ["haryana"] = "06",
        ["delhi"] = "07", ["rajasthan"] = "08", ["uttar pradesh"] = "09",
        ["bihar"] = "10", ["sikkim"] = "11", ["arunachal pradesh"] = "12",
        ["nagaland"] = "13", ["manipur"] = "14", ["mizoram"] = "15",
        ["tripura"] = "16", ["meghalaya"] = "17", ["assam"] = "18",
        ["west bengal"] = "19", ["jharkhand"] = "20", ["odisha"] = "21",
        ["chhattisgarh"] = "22", ["madhya pradesh"] = "23", ["gujarat"] = "24",
        ["dadra and nagar haveli and daman and diu"] = "26", ["maharashtra"] = "27",
        ["andhra pradesh"] = "37", ["karnataka"] = "29", ["goa"] = "30",
        ["lakshadweep"] = "31", ["kerala"] = "32", ["tamil nadu"] = "33",
        ["puducherry"] = "34", ["andaman and nicobar islands"] = "35",
        ["telangana"] = "36", ["ladakh"] = "38"
    };

    private static readonly HashSet<string> UtsWithoutLegislature = new() { "04", "26", "31", "35", "38" };

    public record LineInput(decimal Quantity, decimal Rate, decimal Discount, string DiscountType, decimal TaxPercent, decimal CessPercent);

    public record InvoiceInput(
        IReadOnlyList<LineInput> Items,
        string ProfileCountry,
        string ProfileState,
        string ProfileGstin,
        string ClientState,
        string ClientGstin,
        bool ClientIsSEZ,
        string PlaceOfSupply,
        bool ShowGST,
        bool TaxInclusive,
        bool ReverseCharge,
        bool ShowRoundOff,
        decimal InvoiceDiscountValue,
        string InvoiceDiscountType,
        decimal TcsRate,
        decimal TdsRate,
        decimal TcsCumulativeThisYear,
        decimal TdsCumulativeThisYear,
        bool ShowTCS,
        bool ShowTDS);

    public record LineResult(decimal Qty, decimal Rate, decimal Disc, decimal TaxPct, decimal CessPct, decimal Gross, decimal AfterDisc, decimal Taxable, decimal Tax, decimal Cess);

    public record Result(
        decimal Subtotal, decimal TotalDiscount, decimal TaxableAmount,
        decimal Cgst, decimal Sgst, decimal Utgst, decimal Igst, decimal Cess,
        decimal TcsAmount, decimal TdsAmount, decimal RoundOff,
        decimal InvoiceDiscountAmount, string InvoiceDiscountType, decimal InvoiceDiscountValue,
        decimal Total, decimal NetReceivable, decimal TotalTaxAmount,
        bool IsInterstate, bool IsIntraUT, bool IsUnionTerritory,
        bool TaxInclusive, IReadOnlyList<string> Warnings, bool NeedsProfileFix,
        IReadOnlyList<LineResult> Lines);

    // Resolves a state name, a two-digit GST state code or a GSTIN to the GST state code
    // used for the intra-state/inter-state decision. Empty means "not resolvable".
    public static string ResolveStateCode(string? stateOrGstin)
    {
        if (string.IsNullOrWhiteSpace(stateOrGstin)) return "";
        var s = stateOrGstin.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{2}[A-Z0-9]{13}$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return NormalizeStateCode(s[..2]);
        if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{2}$"))
            return NormalizeStateCode(s);
        return GstStateCodes.TryGetValue(s.ToLowerInvariant(), out var code) ? NormalizeStateCode(code) : "";
    }

    // 28 (old Dadra & Nagar Haveli) and 25 (old Daman & Diu) merged into 26.
    private static string NormalizeStateCode(string code) =>
        code == "28" ? "37" : code == "25" ? "26" : code;

    public static Result Calculate(InvoiceInput input)
    {
        var warnings = new List<string>();
        var items = input.Items ?? new List<LineInput>();

        var lines = items.Select(item =>
        {
            var qty = Nn(item.Quantity);
            var rate = Nn(item.Rate);
            var net = qty * rate;
            var rawDisc = Nn(item.Discount);
            decimal disc = 0;
            if (rawDisc > 0 && net > 0)
            {
                if (item.DiscountType == "percent")
                    disc = Math.Min(net, (net * Math.Min(rawDisc, 100m)) / 100m);
                else
                    disc = Math.Min(net, rawDisc);
            }
            var taxPct = Nn(item.TaxPercent);
            var cessPct = Nn(item.CessPercent);
            var gross = qty * rate;
            var afterDisc = Math.Max(0m, gross - disc);
            var applyTax = input.ShowGST;
            decimal taxable = (applyTax && input.TaxInclusive && taxPct > 0) ? afterDisc / (1 + taxPct / 100m) : afterDisc;
            var tax = applyTax ? R2(taxable * taxPct / 100m) : 0m;
            var cess = applyTax ? R2(taxable * cessPct / 100m) : 0m;
            return new LineResult(qty, rate, R2(disc), taxPct, cessPct, R2(gross), R2(afterDisc), R2(taxable), tax, cess);
        }).ToList();

        var subtotal = R2(lines.Sum(l => l.Gross));
        var totalDiscount = R2(lines.Sum(l => l.Disc));
        var taxableAmount = R2(lines.Sum(l => l.Taxable));
        var taxTotal = R2(lines.Sum(l => l.Tax));
        var cessTotal = R2(lines.Sum(l => l.Cess));

        var isIndia = string.Equals(input.ProfileCountry, "India", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(input.ProfileCountry);
        var businessState = (input.ProfileState ?? "").Trim();
        var clientState = (input.ClientState ?? "").Trim();
        var placeOfSupplyRaw = (input.PlaceOfSupply ?? clientState).Trim();

        var businessCode = InvoiceCalculator.ResolveStateCode(businessState.Length > 0 ? businessState : input.ProfileGstin);
        var posCode = InvoiceCalculator.ResolveStateCode(placeOfSupplyRaw.Length > 0 ? placeOfSupplyRaw : input.ClientGstin);

        bool needsProfileFixLocal = false;
        if (isIndia && input.ShowGST && string.IsNullOrWhiteSpace(businessState))
        {
            warnings.Add("Your business state is not set.");
            needsProfileFixLocal = true;
        }
        if (isIndia && input.ShowGST && string.IsNullOrWhiteSpace(placeOfSupplyRaw))
        {
            warnings.Add("Place of supply is not set. Falling back to client state.");
        }

        var isSEZ = input.ClientIsSEZ;
        var isInterstate = isIndia && (isSEZ || (!string.IsNullOrEmpty(businessCode) && !string.IsNullOrEmpty(posCode) && businessCode != posCode));
        var isIntraUT = isIndia && !isInterstate && !string.IsNullOrEmpty(businessCode) && businessCode == posCode && UtsWithoutLegislature.Contains(businessCode.PadLeft(2, '0'));

        // symmetric split
        var halfPaise = Math.Round(taxTotal * 100m, MidpointRounding.AwayFromZero) / 2m;
        var cgstHalf = Math.Floor(halfPaise) / 100m;
        var sgstHalf = R2(Math.Ceiling(halfPaise) / 100m);
        var cgst = isIndia && !isInterstate ? cgstHalf : 0m;
        var sgst = isIndia && !isInterstate && !isIntraUT ? sgstHalf : 0m;
        var utgst = isIndia && isIntraUT ? sgstHalf : 0m;
        var igst = isIndia ? (isInterstate ? taxTotal : 0m) : taxTotal;

        // RCM
        var isReverseCharge = input.ReverseCharge && input.ShowGST;

        // baseTotal
        decimal baseTotal;
        if (input.TaxInclusive && input.ShowGST)
            baseTotal = subtotal - totalDiscount;
        else
            baseTotal = taxableAmount + taxTotal;

        // TDS/TCS
        var tcsCumBefore = input.TcsCumulativeThisYear;
        var tdsCumBefore = input.TdsCumulativeThisYear;
        var receiptIncludingGst = R2(taxableAmount + taxTotal + cessTotal);
        decimal marginalTcsBase = tcsCumBefore >= 5_000_000m
            ? receiptIncludingGst
            : Math.Max(0m, (tcsCumBefore + receiptIncludingGst) - 5_000_000m);
        decimal marginalTdsBase = tdsCumBefore >= 5_000_000m
            ? receiptIncludingGst
            : Math.Max(0m, (tdsCumBefore + receiptIncludingGst) - 5_000_000m);

        var tcsRate = input.TcsRate;
        var tdsRate = input.TdsRate;
        var tcsAmount = (input.ShowTCS && tcsRate > 0) ? R2(marginalTcsBase * tcsRate / 100m) : 0m;
        var tdsAmount = (input.ShowTDS && tdsRate > 0) ? R2(marginalTdsBase * tdsRate / 100m) : 0m;

        // invoice-level discount
        var invDiscValue = Nn(input.InvoiceDiscountValue);
        var invDiscType = input.InvoiceDiscountType == "percent" ? "percent" : "fixed";
        var cessOnInvoice = cessTotal;
        var preInvDiscTotal = baseTotal + tcsAmount + cessOnInvoice;
        decimal invoiceDiscountAmount = invDiscType == "percent"
            ? Math.Min(preInvDiscTotal, R2(preInvDiscTotal * Math.Min(invDiscValue, 100m) / 100m))
            : Math.Min(preInvDiscTotal, R2(invDiscValue));

        var totalBeforeRound = preInvDiscTotal - invoiceDiscountAmount;
        var roundOff = input.ShowRoundOff ? R2(Math.Round(totalBeforeRound, MidpointRounding.AwayFromZero) - totalBeforeRound) : 0m;
        var total = R2(totalBeforeRound + roundOff);

        var zeroTaxOnTotals = false;
        var totalTaxAmount = R2(
            (zeroTaxOnTotals ? 0 : cgst) + (zeroTaxOnTotals ? 0 : sgst) + (zeroTaxOnTotals ? 0 : utgst) +
            (zeroTaxOnTotals ? 0 : igst) + (zeroTaxOnTotals ? 0 : cessTotal));

        var result = new Result(
            subtotal, totalDiscount, taxableAmount,
            zeroTaxOnTotals ? 0 : cgst, zeroTaxOnTotals ? 0 : sgst, zeroTaxOnTotals ? 0 : utgst, zeroTaxOnTotals ? 0 : igst, cessTotal,
            tcsAmount, tdsAmount, roundOff,
            invoiceDiscountAmount, invDiscType, invDiscValue,
            total, R2(total - tdsAmount), totalTaxAmount,
            isInterstate, isIntraUT, isIntraUT,
            input.TaxInclusive && input.ShowGST,
            warnings, needsProfileFixLocal, lines);

        return result;
    }

    private static decimal Nn(decimal n) => n > 0 ? n : 0m;
    private static decimal R2(decimal n) => Math.Round(n * 100m, MidpointRounding.AwayFromZero) / 100m;
}