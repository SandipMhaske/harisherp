using System.Text.Json;

namespace HarishERP.Domain.Services;

/// <summary>
/// Minimal GSTR-2B reader (portal `docdata.b2b` or bare `b2b`). Read-only: extracts
/// supplier invoice tax so eligible ITC can be totalled and matched to purchase bills.
/// </summary>
public static class Gstr2bParser
{
    public sealed record Document(
        string SupplierGstin, string SupplierName, string InvoiceNumber, string? InvoiceDate,
        decimal InvoiceValue, decimal TaxableValue, decimal Cgst, decimal Sgst, decimal Igst, decimal Cess,
        bool ItcEligible);

    public static List<Document> Parse(JsonElement root)
    {
        if (!TryFindB2b(root, out var b2b) || b2b.ValueKind != JsonValueKind.Array) return [];
        var docs = new List<Document>();
        foreach (var entry in b2b.EnumerateArray())
        {
            var gstin = Str(entry, "ctin");
            var name = Str(entry, "trdnm");
            if (!entry.TryGetProperty("inv", out var invoices) || invoices.ValueKind != JsonValueKind.Array) continue;
            foreach (var inv in invoices.EnumerateArray())
            {
                decimal taxable = 0, cgst = 0, sgst = 0, igst = 0, cess = 0;
                var eligible = true;
                if (inv.TryGetProperty("itms", out var items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        if (!item.TryGetProperty("itm_det", out var det)) continue;
                        taxable += Dec(det, "txval");
                        cgst += Dec(det, "camt");
                        sgst += Dec(det, "samt");
                        igst += Dec(det, "iamt");
                        cess += Dec(det, "csamt");
                        if (string.Equals(Str(det, "itcavl"), "N", StringComparison.OrdinalIgnoreCase)) eligible = false;
                    }
                }
                docs.Add(new Document(
                    gstin, name, Str(inv, "inum"), Str(inv, "dt") is { Length: > 0 } dt ? dt : null,
                    Dec(inv, "val"), taxable, cgst, sgst, igst, cess, eligible));
            }
        }
        return docs;
    }

    private static bool TryFindB2b(JsonElement root, out JsonElement b2b)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("b2b", out b2b)) return true;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("docdata", out var docdata) &&
            docdata.ValueKind == JsonValueKind.Object && docdata.TryGetProperty("b2b", out b2b)) return true;
        b2b = default;
        return false;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static decimal Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.TryGetDecimal(out var d) ? d : 0m;
}
