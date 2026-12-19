using System.Text.Json;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/reports/gstr2b")]
[Authorize]
[RequirePermission("gst.view")]
[RequireModule("gst")]
public sealed class Gstr2bController : ControllerBase
{
    private readonly AppDbContext _db;
    public Gstr2bController(AppDbContext db) => _db = db;

    /// <summary>
    /// Match an uploaded GSTR-2B JSON against purchase bills and total eligible ITC.
    /// Accepts the portal shape (`docdata.b2b`) or a bare `b2b` array. Read-only.
    /// </summary>
    [HttpPost("match")]
    public async Task<IActionResult> Match([FromBody] JsonElement body, CancellationToken ct)
    {
        List<Gstr2bParser.Document> docs;
        try { docs = Gstr2bParser.Parse(body); }
        catch (JsonException) { return BadRequest(new { error = "Not valid GSTR-2B JSON (expected docdata.b2b or b2b)" }); }
        if (docs.Count == 0) return BadRequest(new { error = "No b2b documents found in the file" });

        var gstins = docs.Select(d => d.SupplierGstin).Where(g => g.Length > 0).Distinct().ToList();
        var purchases = await _db.Purchases
            .Where(p => gstins.Contains(p.SupplierGstin))
            .ToListAsync(ct);

        var rows = new List<object>();
        var matched = 0;
        foreach (var doc in docs)
        {
            var purchase = purchases.FirstOrDefault(p =>
                Same(p.SupplierGstin, doc.SupplierGstin) && Same(p.InvoiceNumber, doc.InvoiceNumber));
            if (purchase is not null) matched++;
            rows.Add(new
            {
                doc.SupplierGstin, doc.SupplierName, doc.InvoiceNumber, doc.InvoiceDate, doc.InvoiceValue,
                doc.TaxableValue, doc.Cgst, doc.Sgst, doc.Igst, doc.Cess,
                matched = purchase is not null,
                purchaseId = purchase?.Id,
                purchaseTotal = purchase?.TotalAmount,
                itcEligible = doc.ItcEligible,
                status = purchase is not null ? "matched" : "missing-in-books"
            });
        }

        var eligible = docs.Where(d => d.ItcEligible).ToList();
        return Ok(new
        {
            documents = docs.Count,
            matched,
            unmatched = docs.Count - matched,
            itcEligibleCount = eligible.Count,
            totalTaxable = eligible.Sum(d => d.TaxableValue),
            totalCgst = eligible.Sum(d => d.Cgst),
            totalSgst = eligible.Sum(d => d.Sgst),
            totalIgst = eligible.Sum(d => d.Igst),
            totalCess = eligible.Sum(d => d.Cess),
            totalItc = eligible.Sum(d => d.Cgst + d.Sgst + d.Igst + d.Cess),
            rows
        });
    }

    private static bool Same(string? a, string? b) =>
        string.Equals((a ?? "").Replace(" ", "").Trim(), (b ?? "").Replace(" ", "").Trim(), StringComparison.OrdinalIgnoreCase);
}
