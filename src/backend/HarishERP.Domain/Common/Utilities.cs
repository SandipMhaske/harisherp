using System.Globalization;
using System.Text;

namespace HarishERP.Domain.Common;

/// <summary>
/// Small shared helpers used across the tenant ERP services.
/// </summary>
public static class Utilities
{
    private static readonly string[] A =
    [
        "", "One ", "Two ", "Three ", "Four ", "Five ", "Six ", "Seven ", "Eight ", "Nine ", "Ten ",
        "Eleven ", "Twelve ", "Thirteen ", "Fourteen ", "Fifteen ", "Sixteen ", "Seventeen ", "Eighteen ", "Nineteen "
    ];

    private static readonly string[] B = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

    /// <summary>Legacy `CLIENT_GROUPS`.</summary>
    public static readonly string[] ClientGroups = ["Retailer", "Wholesaler", "Dealer", "Distributor", "Direct Customer", "Other"];

    /// <summary>Legacy `numberToWords`: Indian crore/lakh, "Rupees"/"Paise", "... Only". `0` -> "Zero Rupees Only".
/// Semantics match legacy; whitespace normalized to single spaces (legacy emits occasional doubles). </summary>
    public static string NumberToWords(decimal num)
    {
        if (num == 0m) return "Zero Rupees Only";

        var rounded = Math.Round(num * 100m) / 100m;
        var rupees = (long)Math.Floor(rounded);
        var paise = (int)Math.Round((rounded - rupees) * 100m, MidpointRounding.AwayFromZero);

        var result = IndianFormat(rupees) + " Rupees";
        if (paise > 0) result += " and " + IndianFormat(paise) + " Paise";
        return result + " Only";
    }

    /// <summary>Legacy `maskAccountNumber`: preserve length cue without leaking; "••••" + last 4; len ≤ 4 unchanged.</summary>
    public static string MaskAccountNumber(string? n)
    {
        var s = (n ?? "").Trim();
        if (s.Length <= 4) return s;
        return "••••" + s[^4..];
    }

    /// <summary>Legacy `sanitizeWhatsAppPhone`: digits only (no +, spaces, dashes, parens); empty -> empty.</summary>
    public static string SanitizeWhatsAppPhone(string? phone)
    {
        if (string.IsNullOrEmpty(phone)) return "";
        var sb = new StringBuilder(phone.Length);
        foreach (var ch in phone)
            if (char.IsDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    /// <summary>Legacy `openWhatsAppShare` URL (share only; caller opens). `wa.me`-style api.whatsapp.com; new-tab is caller's job.</summary>
    public static string WhatsAppShareUrl(string? phone, string? message)
    {
        var clean = SanitizeWhatsAppPhone(phone);
        var encoded = Uri.EscapeDataString(message ?? "");
        return string.IsNullOrEmpty(clean)
            ? $"https://api.whatsapp.com/send?text={encoded}"
            : $"https://api.whatsapp.com/send?phone={clean}&text={encoded}";
    }

    /// <summary>Legacy `isValidUpiId`. </summary>
    public static bool IsValidUpiId(string? s)
    {
        var v = (s ?? "").Trim();
        var at = v.IndexOf('@');
        if (at <= 0 || at != v.LastIndexOf('@') || at == v.Length - 1) return false;
        // /^[\w.\-]+@[\w.\-]+$/
        static bool ok(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-';
        for (var i = 0; i < v.Length; i++)
        {
            if (i == at) continue;
            if (!ok(v[i])) return false;
        }
        return true;
    }

    /// <summary>Legacy `formatCurrency`: en-IN for INR, en-US otherwise, currency symbol, 2 decimals. `null`/0 safe.</summary>
    public static string FormatCurrency(decimal amount, string? currency = "INR")
    {
        var code = string.IsNullOrWhiteSpace(currency) ? "INR" : currency.Trim().ToUpperInvariant();
        var culture = code == "INR" ? CultureInfo.GetCultureInfo("en-IN") : CultureInfo.GetCultureInfo("en-US");
        try
        {
            return amount.ToString("C2", new NumberFormatInfo
            {
                CurrencySymbol = culture.NumberFormat.CurrencySymbol,
                CurrencyDecimalSeparator = culture.NumberFormat.CurrencyDecimalSeparator,
                CurrencyGroupSeparator = culture.NumberFormat.CurrencyGroupSeparator,
                CurrencyGroupSizes = culture.NumberFormat.CurrencyGroupSizes,
                CurrencyPositivePattern = culture.NumberFormat.CurrencyPositivePattern,
                CurrencyNegativePattern = culture.NumberFormat.CurrencyNegativePattern,
                NegativeSign = culture.NumberFormat.NegativeSign
            });
        }
        catch (FormatException) { return amount.ToString("0.00", CultureInfo.InvariantCulture); }
    }

    /// <summary>Legacy `formatExchangeRateLine`: "1 USD = 83.1500 INR"; empty when same currency or no rate.</summary>
    public static string FormatExchangeRateLine(string? currency, decimal rate, string? baseCurrency = "INR")
    {
        var code = (currency ?? "").Trim().ToUpperInvariant();
        var baseCode = string.IsNullOrWhiteSpace(baseCurrency) ? "INR" : baseCurrency.Trim().ToUpperInvariant();
        if (rate == 0m || code.Length == 0 || code == baseCode) return "";
        return FormattableString.Invariant($"1 {code} = {rate:F4} {baseCode}");
    }

    /// <summary>Legacy InvoicePreview UPI payload: `upi://pay?pa=...&amp;pn=...&amp;am=...&amp;cu=INR&amp;tn=...`.</summary>
    public static string BuildUpiUri(string upiId, string? payeeName, decimal amount, string? note = null)
    {
        var uri = new StringBuilder("upi://pay?pa=").Append(Uri.EscapeDataString(upiId.Trim()));
        if (!string.IsNullOrWhiteSpace(payeeName))
            uri.Append("&pn=").Append(Uri.EscapeDataString(payeeName.Trim()));
        uri.Append("&am=").Append(amount.ToString("0.00", CultureInfo.InvariantCulture)).Append("&cu=INR");
        if (!string.IsNullOrWhiteSpace(note))
            uri.Append("&tn=").Append(Uri.EscapeDataString(note.Trim()));
        return uri.ToString();
    }

    // ---- Indian format (crore / lakh / thousand / hundred); single-space output (legacy trims ends only) ----
    private static string ConvertToWords(long n)
    {
        if (n < 20) return A[n].TrimEnd(); // trim legacy trailing space -> single-space output
        var tens = B[n / 10];
        var rem = n % 10;
        return rem != 0 ? tens + " " + A[rem].TrimEnd() : tens;
    }

    private static string IndianFormat(long n)
    {
        var res = new StringBuilder();
        var crore = n / 10_000_000; n -= crore * 10_000_000;
        var lakh = n / 100_000; n -= lakh * 100_000;
        var thousand = n / 1_000; n -= thousand * 1_000;
        var hundred = n / 100; n -= hundred * 100;

        if (crore > 0) res.Append(ConvertToWords(crore)).Append(" Crore ");
        if (lakh > 0) res.Append(ConvertToWords(lakh)).Append(" Lakh ");
        if (thousand > 0) res.Append(ConvertToWords(thousand)).Append(" Thousand ");
        if (hundred > 0) res.Append(ConvertToWords(hundred)).Append(" Hundred ");
        if (n > 0)
        {
            if (res.Length > 0) res.Append("and ");
            res.Append(ConvertToWords(n));
        }
        return res.ToString().Trim();
    }
}
