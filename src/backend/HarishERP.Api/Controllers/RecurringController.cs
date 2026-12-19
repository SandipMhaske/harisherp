using HarishERP.Api.Authorization;
using System.Text.Json;
using HarishERP.Api.Hubs;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/recurring")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("recurring")]
public sealed class RecurringController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ErpHub> _hub;
    private readonly ITenantContext _tenants;
    public RecurringController(AppDbContext db, IHubContext<ErpHub> hub, ITenantContext tenants) { _db = db; _hub = hub; _tenants = tenants; }

    private static readonly string[] Frequencies = ["daily", "weekly", "monthly", "quarterly", "yearly"];
    private static readonly string[] EndModes = ["none", "maxOccurrences", "endDate"];

    private static string? Validate(RecurringInvoice req, out string frequency, out string endMode)
    {
        frequency = (req.Frequency ?? "monthly").Trim().ToLowerInvariant();
        endMode = (req.EndMode ?? "none").Trim();
        if (string.IsNullOrWhiteSpace(req.Name)) return "Template name is required.";
        if (!Frequencies.Contains(frequency)) return "Frequency must be daily, weekly, monthly, quarterly or yearly.";
        if (!EndModes.Contains(endMode)) return "End mode must be none, maxOccurrences or endDate.";
        if (req.MaxOccurrences < 0) return "Max occurrences cannot be negative.";
        if (endMode == "endDate" && req.EndDate is null) return "End date is required for endDate templates.";
        if (endMode == "maxOccurrences" && req.MaxOccurrences <= 0) return "Max occurrences must be greater than zero.";
        return null;
    }

    [HttpGet] public async Task<ActionResult<List<RecurringInvoice>>> List(CancellationToken ct) => Ok(await _db.RecurringInvoices.OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<RecurringInvoice>> Create([FromBody] RecurringInvoice req, CancellationToken ct)
    {
        var error = Validate(req, out var frequency, out var endMode);
        if (error is not null) return BadRequest(new { error });
        var tpl = new RecurringInvoice
        {
            Name = req.Name.Trim(),
            Enabled = req.Enabled,
            Frequency = frequency,
            Interval = Math.Max(1, req.Interval),
            NextDate = req.NextDate?.Date,
            EndMode = endMode,
            EndDate = req.EndDate?.Date,
            MaxOccurrences = req.MaxOccurrences,
            InvoiceSnapshotJson = string.IsNullOrWhiteSpace(req.InvoiceSnapshotJson) ? "{}" : req.InvoiceSnapshotJson
        };
        _db.RecurringInvoices.Add(tpl);
        await _db.SaveChangesAsync(ct);
        return Ok(tpl);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] RecurringInvoice req, CancellationToken ct)
    {
        var tpl = await _db.RecurringInvoices.FindAsync(new object[] { id }, ct);
        if (tpl is null) return NotFound();
        var error = Validate(req, out var frequency, out var endMode);
        if (error is not null) return BadRequest(new { error });
        tpl.Name = req.Name.Trim();
        tpl.Enabled = req.Enabled;
        tpl.Frequency = frequency;
        tpl.Interval = Math.Max(1, req.Interval);
        tpl.NextDate = req.NextDate?.Date;
        tpl.EndMode = endMode;
        tpl.EndDate = req.EndDate?.Date;
        tpl.MaxOccurrences = req.MaxOccurrences;
        if (!string.IsNullOrWhiteSpace(req.InvoiceSnapshotJson)) tpl.InvoiceSnapshotJson = req.InvoiceSnapshotJson;
        await _db.SaveChangesAsync(ct);
        return Ok(tpl);
    }

    [HttpDelete("{id:guid}")] 
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var r = await _db.RecurringInvoices.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        _db.RecurringInvoices.Remove(r); await _db.SaveChangesAsync(ct); return NoContent();
    }

    [HttpPost("{id:guid}/generate")]
    public async Task<IActionResult> GenerateNow(Guid id, CancellationToken ct)
    {
        var tpl = await _db.RecurringInvoices.FindAsync(new object[] { id }, ct);
        if (tpl is null) return NotFound();
        return await GenerateTemplate(tpl, ct);
    }

    /// <summary>Auto-fire entry point: generate every enabled template whose NextDate is due.</summary>
    public async Task<int> GenerateDueAsync(CancellationToken ct)
    {
        var today = DateTime.UtcNow.Date;
        var due = await _db.RecurringInvoices
            .Where(r => r.Enabled && r.NextDate != null && r.NextDate <= today)
            .OrderBy(r => r.NextDate)
            .ToListAsync(ct);
        var generated = 0;
        foreach (var tpl in due)
        {
            var result = await GenerateTemplate(tpl, ct);
            if (result is OkObjectResult) generated++;
        }
        return generated;
    }

    private async Task<IActionResult> GenerateTemplate(RecurringInvoice tpl, CancellationToken ct)
    {
        if (!tpl.Enabled) return BadRequest(new { error = "Template is disabled" });
        var due = tpl.NextDate?.Date;
        if (due is null || due > DateTime.UtcNow.Date) return BadRequest(new { error = "Template is not due" });
        if (tpl.MaxOccurrences > 0 && tpl.Occurrences >= tpl.MaxOccurrences)
            return Conflict(new { error = "Maximum occurrences reached" });
        if (tpl.EndMode == "endDate" && tpl.EndDate.HasValue && due > tpl.EndDate.Value.Date)
            return Conflict(new { error = "End date reached" });
        if (tpl.EndMode == "maxOccurrences" && tpl.MaxOccurrences > 0 && tpl.Occurrences >= tpl.MaxOccurrences)
            return Conflict(new { error = "Maximum occurrences reached" });

        var prefix = PrefixFor(tpl.InvoiceSnapshotJson);
        var metaResult = await new MetaController(_db).Increment($"counter_{prefix}", ct);
        var ok = metaResult.Result as OkObjectResult;
        var metaJson = ok?.Value is null ? "{}" : JsonSerializer.Serialize(ok.Value);
        using var metaDoc = JsonDocument.Parse(metaJson);
        var invoiceNumber = metaDoc.RootElement.TryGetProperty("value", out var value)
            ? value.GetString() ?? Guid.NewGuid().ToString("N")
            : Guid.NewGuid().ToString("N");

        var request = BuildRequest(tpl, invoiceNumber, due.Value);
        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
        var idemKey = $"recurring:{tpl.Id}:{due:yyyy-MM-dd}";
        var created = await new InvoicesController(_db, _hub, _tenants).CreateGenerated(request, idemKey, ct);
        if (created.Result is not CreatedAtActionResult)
            return created.Result ?? BadRequest(new { error = "Could not generate invoice" });

        tpl.Occurrences++;
        tpl.LastGenerated = DateTime.UtcNow.Date;
        tpl.NextDate = Advance(due.Value, tpl.Frequency, tpl.Interval <= 0 ? 1 : tpl.Interval);
        await _db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return Ok(new { success = true, invoiceNumber, nextDate = tpl.NextDate });
    }

    private static string PrefixFor(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var type = doc.RootElement.TryGetProperty("invoiceType", out var t) ? t.GetString() : "tax-invoice";
            return type switch
            {
                "credit-note" => "CN", "proforma" => "EST", "bill-of-supply" => "BOS",
                "composition" => "COMP", "delivery-challan" => "DC", _ => "INV"
            };
        }
        catch (JsonException) { return "INV"; }
    }

    private static CreateInvoiceRequest BuildRequest(RecurringInvoice tpl, string number, DateTime date)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(tpl.InvoiceSnapshotJson) ? "{}" : tpl.InvoiceSnapshotJson);
        var root = doc.RootElement;
        string Str(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        bool Bool(string name) => root.TryGetProperty(name, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False) && v.GetBoolean();
        decimal Dec(string name) => root.TryGetProperty(name, out var v) && v.TryGetDecimal(out var d) ? d : 0m;
        Guid? GuidOrNull(string name) => root.TryGetProperty(name, out var v) && Guid.TryParse(v.GetString(), out var g) ? g : null;

        var items = new List<InvoiceItemRequest>();
        if (root.TryGetProperty("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var elem in arr.EnumerateArray())
            {
                decimal ItemDec(string name) => elem.TryGetProperty(name, out var v) && v.TryGetDecimal(out var d) ? d : 0m;
                string ItemStr(string name) => elem.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                items.Add(new InvoiceItemRequest(
                    ProductId: null,
                    ProductName: ItemStr("name"),
                    Hsn: ItemStr("hsn"),
                    Unit: string.IsNullOrWhiteSpace(ItemStr("unit")) ? "Nos" : ItemStr("unit"),
                    Quantity: ItemDec("quantity"),
                    Rate: ItemDec("rate"),
                    Discount: ItemDec("discount"),
                    DiscountType: string.IsNullOrWhiteSpace(ItemStr("discountType")) ? "fixed" : ItemStr("discountType"),
                    TaxPercent: ItemDec("taxPercent"),
                    CessPercent: ItemDec("cessPercent")));
            }
        }

        return new CreateInvoiceRequest(
            InvoiceNumber: number,
            InvoiceType: string.IsNullOrWhiteSpace(Str("invoiceType")) ? "tax-invoice" : Str("invoiceType"),
            ClientId: GuidOrNull("clientId"),
            ClientName: Str("clientName"),
            InvoiceDate: date,
            Currency: string.IsNullOrWhiteSpace(Str("currency")) ? "INR" : Str("currency"),
            TaxInclusive: Bool("taxInclusive"),
            ShowGST: Bool("showGST"),
            ReverseCharge: Bool("reverseCharge"),
            ShowRoundOff: Bool("showRoundOff"),
            InvoiceDiscountValue: Dec("invoiceDiscountValue"),
            InvoiceDiscountType: string.IsNullOrWhiteSpace(Str("invoiceDiscountType")) ? "fixed" : Str("invoiceDiscountType"),
            TcsRate: Dec("tcsRate"),
            TdsRate: Dec("tdsRate"),
            TcsCumulativeThisYear: Dec("tcsCumulativeThisYear"),
            TdsCumulativeThisYear: Dec("tdsCumulativeThisYear"),
            ShowTCS: Bool("showTCS"),
            ShowTDS: Bool("showTDS"),
            ProfileState: Str("profileState"),
            ProfileCountry: string.IsNullOrWhiteSpace(Str("profileCountry")) ? "India" : Str("profileCountry"),
            ProfileGstin: Str("profileGstin"),
            ClientState: Str("clientState"),
            ClientGstin: Str("clientGstin"),
            ClientIsSEZ: Bool("clientIsSEZ"),
            PlaceOfSupply: Str("placeOfSupply"),
            Items: items);
    }

    private static DateTime Advance(DateTime from, string frequency, int interval) => frequency.Trim().ToLowerInvariant() switch
    {
        "daily" => from.AddDays(interval),
        "weekly" => from.AddDays(7 * interval),
        "monthly" => from.AddMonths(interval),
        "quarterly" => from.AddMonths(3 * interval),
        "yearly" => from.AddYears(interval),
        _ => from.AddMonths(interval)
    };
}
