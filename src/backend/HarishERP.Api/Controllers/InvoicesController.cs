using System.Security.Claims;
using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Api.Hubs;
using HarishERP.Api.Services;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/bills")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("billing")]
public sealed class InvoicesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ErpHub> _hub;
    private readonly ITenantContext _tenants;
    public InvoicesController(AppDbContext db, IHubContext<ErpHub> hub, ITenantContext tenants) { _db = db; _hub = hub; _tenants = tenants; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceDto>>> List(
        [FromQuery] string? search = null, [FromQuery] string? status = null, [FromQuery] Guid? clientId = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var q = _db.Invoices.AsQueryable();
        if (clientId.HasValue) q = q.Where(i => i.ClientId == clientId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(i => i.InvoiceNumber.ToLower().Contains(s) || i.ClientNameSnapshot.ToLower().Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToLower();
            q = st == "open"
                ? q.Where(i => i.PaymentStatus != "paid")
                : q.Where(i => i.PaymentStatus == st);
        }
        var total = await q.CountAsync(ct);
        var items = await q.Include(i => i.Items)
            .OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var ids = items.Select(i => i.Id).ToList();
        var attachments = await _db.Attachments.AsNoTracking()
            .Where(a => a.OwnerType == "invoice" && ids.Contains(a.OwnerId))
            .GroupBy(a => a.OwnerId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        return Ok(new PagedResult<InvoiceDto>
        {
            Items = items.Select(i => ToDto(i, attachments.GetValueOrDefault(i.Id))).ToList(),
            TotalCount = total, Page = page, PageSize = pageSize
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> Get(Guid id, CancellationToken ct)
    {
        var inv = await _db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inv is null) return NotFound();
        var attachments = await _db.Attachments.CountAsync(a => a.OwnerType == "invoice" && a.OwnerId == id, ct);
        return Ok(ToDto(inv, attachments));
    }

    [HttpPost]
    public Task<ActionResult<InvoiceDto>> Create([FromBody] CreateInvoiceRequest req, [FromQuery] string? overwrite = null, CancellationToken ct = default)
    {
        var key = FinancialIdempotency.ReadKey(Request);
        if (key is null) return Task.FromResult<ActionResult<InvoiceDto>>(BadRequest(new { error = "Idempotency-Key header required" }));
        return CreateCore(req, overwrite, key, ct);
    }

    // Server-generated occurrences carry their own key; no client header is available here.
    public Task<ActionResult<InvoiceDto>> CreateGenerated(CreateInvoiceRequest req, string key, CancellationToken ct = default) =>
        CreateCore(req, null, key, ct);

    private async Task<ActionResult<InvoiceDto>> CreateCore(CreateInvoiceRequest req, string? overwrite, string key, CancellationToken ct)
    {
        var keyHash = FinancialIdempotency.Hash(_tenants?.TenantKey, ControllerContext?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, "invoice", key);
        var replay = await FinancialIdempotency.ReplayAsync<InvoiceDto>(_db, keyHash, ct);
        if (replay is not null) return CreatedAtAction(nameof(Get), new { id = replay.Id }, replay);
        var allowOverwrite = overwrite == "1" || (bool.TryParse(overwrite, out var parsed) && parsed);
        var items = req.Items ?? new List<InvoiceItemRequest>();
        var prefix = req.InvoiceType switch
        {
            "credit-note" => "CN",
            "proforma" => "EST",
            "bill-of-supply" => "BOS",
            "composition" => "COMP",
            "delivery-challan" => "DC",
            _ => "INV"
        };
        var invoiceNumber = string.IsNullOrWhiteSpace(req.InvoiceNumber)
            ? NewInvoiceNumber(prefix)
            : req.InvoiceNumber!;
        var noGstType = req.InvoiceType is "bill-of-supply" or "composition" or "delivery-challan";
        var isIndia = string.IsNullOrWhiteSpace(req.ProfileCountry)
            || string.Equals(req.ProfileCountry, "India", StringComparison.OrdinalIgnoreCase);
        if (isIndia && !noGstType && req.ShowGST)
        {
            var stateError = ValidateGstStates(req);
            if (stateError is not null) return BadRequest(new { error = stateError });
        }
        if (!allowOverwrite && await _db.Invoices.AnyAsync(i => i.InvoiceNumber == invoiceNumber, ct))
            return Conflict(new { error = "Invoice number already exists" });
        if (allowOverwrite)
        {
            // Keep the replaced invoice as a trashed record instead of creating a second active row.
            var previous = await _db.Invoices.Include(i => i.Items)
                .FirstOrDefaultAsync(i => i.InvoiceNumber == invoiceNumber && !i.IsTrashed, ct);
            if (previous is not null)
            {
                await InvoiceTrashService.ApplyStockAsync(_db, previous, restoring: false, ct);
                previous.IsTrashed = true;
                previous.TrashedAtUtc = DateTime.UtcNow;
            }
        }

        // snapshot product names/hsn
        var productIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = productIds.Count == 0 ? new Dictionary<Guid, Product>() : await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        // minimal scheme pricing: discount-percent/flat adjusts rate before tax calc; buy-x-get-y records free qty after calc.
        var schemeToday = (req.InvoiceDate ?? DateTime.UtcNow.Date).Date;
        var schemeProductIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var schemes = schemeProductIds.Count == 0 ? new List<PricingScheme>() : await _db.PricingSchemes.Where(s => s.Active && s.ProductId.HasValue && schemeProductIds.Contains(s.ProductId.Value)).ToListAsync(ct);
        var calcItems = items.Select(i =>
        {
            var p = i.ProductId.HasValue && products.TryGetValue(i.ProductId.Value, out var prod) ? prod : null;
            var rate = i.Rate;
            var discount = i.Discount;
            var discountType = i.DiscountType;
            if (req.InvoiceType != "credit-note" && i.ProductId.HasValue)
            {
                var sc = schemes.FirstOrDefault(x => x.ProductId == i.ProductId && (x.ValidFrom == null || x.ValidFrom.Value.Date <= schemeToday) && (x.ValidTo == null || x.ValidTo.Value.Date >= schemeToday));
                if (sc?.SchemeType == "discount-percent" && sc.DiscountPercent > 0) { discount = sc.DiscountPercent; discountType = "percent"; }
                else if (sc?.SchemeType == "flat" && sc.DiscountPercent > 0) { rate = Math.Max(0, rate - sc.DiscountPercent); }
            }
            return new InvoiceCalculator.LineInput(i.Quantity, rate, discount, discountType, i.TaxPercent, i.CessPercent);
        }).ToList();

        var calcInput = new InvoiceCalculator.InvoiceInput(
            calcItems,
            req.ProfileCountry ?? "India",
            req.ProfileState ?? "",
            req.ProfileGstin ?? "",
            req.ClientState ?? "",
            req.ClientGstin ?? "",
            req.ClientIsSEZ,
            req.PlaceOfSupply ?? (req.ClientState ?? ""),
            !noGstType && req.ShowGST,
            req.TaxInclusive,
            req.ReverseCharge,
            req.ShowRoundOff,
            req.InvoiceDiscountValue,
            req.InvoiceDiscountType,
            req.TcsRate,
            req.TdsRate,
            req.TcsCumulativeThisYear,
            req.TdsCumulativeThisYear,
            req.ShowTCS,
            req.ShowTDS);

        var calc = InvoiceCalculator.Calculate(calcInput);

        var inv = new Invoice
        {
            InvoiceNumber = invoiceNumber,
            InvoiceType = req.InvoiceType,
            OriginalInvoiceRef = req.OriginalInvoiceRef ?? "",
            ClientId = req.ClientId,
            ClientNameSnapshot = req.ClientName ?? "",
            ReverseCharge = req.ReverseCharge,
            PlaceOfSupply = req.PlaceOfSupply ?? req.ClientState ?? "",
            ClientGstinSnapshot = req.ClientGstin ?? "",
            ClientIsSEZ = req.ClientIsSEZ,
            InvoiceDate = req.InvoiceDate ?? DateTime.UtcNow.Date,
            DueDate = req.DueDate,
            Currency = req.Currency ?? "INR",
            ExchangeRate = req.ExchangeRate <= 0 ? 1m : req.ExchangeRate,
            Subtotal = calc.Subtotal,
            TotalDiscount = calc.TotalDiscount,
            TaxableAmount = calc.TaxableAmount,
            Cgst = calc.Cgst,
            Sgst = calc.Sgst,
            Utgst = calc.Utgst,
            Igst = calc.Igst,
            Cess = calc.Cess,
            TcsAmount = calc.TcsAmount,
            TdsAmount = calc.TdsAmount,
            RoundOff = calc.RoundOff,
            InvoiceDiscountAmount = calc.InvoiceDiscountAmount,
            InvoiceDiscountType = calc.InvoiceDiscountType,
            InvoiceDiscountValue = calc.InvoiceDiscountValue,
            Total = calc.Total,
            NetReceivable = calc.NetReceivable,
            TotalTaxAmount = calc.TotalTaxAmount,
            IsInterstate = calc.IsInterstate,
            IsIntraUT = calc.IsIntraUT,
            TaxInclusive = calc.TaxInclusive,
            PaymentStatus = "unpaid"
        };

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var line = calc.Lines[i];
            var p = it.ProductId.HasValue && products.TryGetValue(it.ProductId.Value, out var prod) ? prod : null;
            inv.Items.Add(new InvoiceItem
            {
                ProductId = it.ProductId,
                ProductNameSnapshot = it.ProductName ?? p?.Name ?? "",
                HsnCodeSnapshot = it.Hsn ?? p?.Hsn ?? "",
                Unit = it.Unit ?? p?.Unit ?? "Nos",
                Quantity = it.Quantity,
                Rate = it.Rate,
                Discount = it.Discount,
                DiscountType = it.DiscountType,
                TaxPercent = it.TaxPercent,
                CessPercent = it.CessPercent,
                Taxable = line.Taxable,
                Tax = line.Tax,
                Cess = line.Cess,
                LineTotal = line.AfterDisc,
                FreeQty = Math.Max(0, it.FreeQty),
                SerialNumbersJson = it.SerialNumbers ?? ""
            });
        }

        // Serial consume/assign (minimal): validate then apply. Sale requires available serial; CN marks returned.
        {
            var serialLines = inv.Items.Where(i => i.ProductId.HasValue).Select(i => new {
                i.ProductId,
                Product = products.TryGetValue(i.ProductId!.Value, out var p) ? p : null,
                Qty = i.Quantity,
                Serials = (i.SerialNumbersJson ?? "").Split(new[] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            }).ToList();
            var serialRows = serialLines.SelectMany(x => x.Serials.Select(sn => new { ProductId = x.ProductId!.Value, Serial = sn })).ToList();
            foreach (var line in serialLines)
            {
                if (inv.InvoiceType != "credit-note" && line.Product?.TrackSerial == true && line.Qty > 0 && line.Serials.Count == 0)
                    return BadRequest(new { error = $"Serials required for {line.Product?.Name}" });
                if (inv.InvoiceType != "credit-note" && line.Product?.TrackSerial == true && line.Qty > 0 && line.Serials.Count != decimal.ToInt32(line.Qty))
                    return BadRequest(new { error = $"Serial count must match qty for {line.Product?.Name}" });
            }
            if (serialRows.Count > 0)
            {
                var dup = serialRows.GroupBy(x => x.Serial, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
                if (dup is not null) return BadRequest(new { error = $"Duplicate serial: {dup.Key}" });
                var sns = serialRows.Select(x => x.Serial).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var rows = await _db.ProductSerials.Where(s => sns.Contains(s.SerialNumber)).ToListAsync(ct);
                foreach (var x in serialRows)
                {
                    var row = rows.FirstOrDefault(s => string.Equals(s.SerialNumber, x.Serial, StringComparison.OrdinalIgnoreCase) && s.ProductId == x.ProductId);
                    if (row is null) return BadRequest(new { error = $"Unknown serial: {x.Serial}" });
                    if (inv.InvoiceType == "credit-note")
                    {
                        if (row.Status is not ("sold" or "returned")) return BadRequest(new { error = $"Serial not sold: {x.Serial}" });
                        row.Status = "returned"; row.SoldAtUtc = null; row.InvoiceId = inv.Id;
                    }
                    else
                    {
                        if (row.Status != "available") return BadRequest(new { error = $"Serial not available: {x.Serial}" });
                        row.Status = "sold"; row.SoldAtUtc = DateTime.UtcNow; row.InvoiceId = inv.Id;
                    }
                }
            }
        }


        var stockSign = inv.InvoiceType == "credit-note" ? 1m : -1m;
        foreach (var it in items.Where(i => i.ProductId.HasValue && i.Quantity != 0))
        {
            if (!products.TryGetValue(it.ProductId!.Value, out var product)) continue;
            var delta = stockSign * it.Quantity;
            var unitCost = Math.Max(0, product.AverageCost);
            var totalCost = Math.Round(Math.Abs(it.Quantity) * unitCost, 4);
            if (stockSign < 0)
            {
                var consumed = await InventoryCosting.ConsumeAsync(_db, product, it.Quantity, ct);
                unitCost = consumed.UnitCost;
                totalCost = consumed.TotalCost;
            }
            else
            {
                InventoryCosting.ReturnLayer(_db, product, it.Quantity, unitCost, "return", inv.InvoiceNumber, inv.InvoiceDate);
            }
            product.Stock += delta;
            _db.StockMoves.Add(new StockMove
            {
                ProductId = it.ProductId.Value,
                Type = "adjustment",
                Delta = delta,
                Qty = Math.Abs(it.Quantity),
                Godown = null,
                Reason = inv.InvoiceType == "credit-note" ? "credit-note" : "sale",
                Note = $"{inv.InvoiceNumber} {inv.InvoiceType}",
                Date = inv.InvoiceDate,
                UnitCost = unitCost,
                TotalCost = totalCost
            });
        }
        // simple scheme/free-qty: buy-x-get-y on matching product lines (records free qty; does not change tax/price)
        if (inv.InvoiceType != "credit-note")
        {
            var today = inv.InvoiceDate.Date;
            var pids = inv.Items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
            if (pids.Count > 0)
            {
                var freeSchemes = await _db.PricingSchemes.Where(s => s.Active && s.ProductId.HasValue && pids.Contains(s.ProductId.Value)).ToListAsync(ct);
                foreach (var line in inv.Items.Where(i => i.ProductId.HasValue && i.Quantity > 0))
                {
                    var sc = freeSchemes.FirstOrDefault(x => x.ProductId == line.ProductId && x.BuyQty > 0 && x.FreeQty > 0 && (x.ValidFrom == null || x.ValidFrom.Value.Date <= today) && (x.ValidTo == null || x.ValidTo.Value.Date >= today));
                    if (sc is null) continue;
                    line.FreeQty = Math.Floor(line.Quantity / sc.BuyQty) * sc.FreeQty;
                }
            }
        }

        // FEFO: sale-type bills consume earliest-expiry saleable batches. Credit notes restore original batch allocations when linked.
        {
            var batchProductIds = items.Where(i => i.ProductId.HasValue && i.Quantity > 0)
                .Select(i => i.ProductId!.Value).Distinct().ToList();
            var sourceBatchByProduct = new Dictionary<Guid, List<(Guid BatchId, string BatchNumber, decimal Qty)>>();
            if (inv.InvoiceType == "credit-note" && !string.IsNullOrWhiteSpace(inv.OriginalInvoiceRef))
            {
                var originals = await _db.Invoices.Include(i => i.Items)
                    .Where(i => i.InvoiceNumber == inv.OriginalInvoiceRef || i.Id.ToString() == inv.OriginalInvoiceRef)
                    .ToListAsync(ct);
                foreach (var src in originals)
                foreach (var si in src.Items.Where(x => x.ProductId.HasValue && !string.IsNullOrWhiteSpace(x.BatchAllocationsJson)))
                {
                    try
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(si.BatchAllocationsJson);
                        if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) continue;
                        var list = sourceBatchByProduct.TryGetValue(si.ProductId!.Value, out var l) ? l : (sourceBatchByProduct[si.ProductId.Value] = new());
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            if (el.TryGetProperty("batchId", out var idEl) && Guid.TryParse(idEl.GetString(), out var bid)
                                && el.TryGetProperty("qty", out var qtyEl) && qtyEl.TryGetDecimal(out var q) && q > 0)
                                list.Add((bid, el.TryGetProperty("batchNumber", out var bn) ? bn.GetString() ?? "" : "", q));
                        }
                    }
                    catch { }
                }
                foreach (var id in sourceBatchByProduct.Values.SelectMany(v => v).Select(v => v.BatchId).Distinct())
                    if (!batchProductIds.Contains(id)) { /* batch ids resolved below */ }
            }
            var sourceBatchIds = sourceBatchByProduct.Values.SelectMany(v => v).Select(x => x.BatchId).Distinct().ToList();
            var saleBatches = batchProductIds.Count == 0 && sourceBatchIds.Count == 0
                ? new List<ProductBatch>()
                : await _db.ProductBatches.Where(b => batchProductIds.Contains(b.ProductId) || sourceBatchIds.Contains(b.Id)).ToListAsync(ct);
            for (var i = 0; i < items.Count && i < inv.Items.Count; i++)
            {
                var it = items[i];
                if (!it.ProductId.HasValue || it.Quantity <= 0) continue;
                if (inv.InvoiceType == "credit-note")
                {
                    if (!sourceBatchByProduct.TryGetValue(it.ProductId.Value, out var src)) continue;
                    var remaining = it.Quantity;
                    var applied = new List<object>();
                    foreach (var a in src.ToList())
                    {
                        if (remaining <= 0) break;
                        var batch = saleBatches.FirstOrDefault(b => b.Id == a.BatchId);
                        if (batch is null) continue;
                        var take = Math.Min(remaining, a.Qty);
                        var idx = src.IndexOf(a); src[idx] = (a.BatchId, a.BatchNumber, a.Qty - take); remaining -= take;
                        batch.AvailableQty = Math.Round(batch.AvailableQty + take, 3);
                        applied.Add(new { batchId = a.BatchId, batchNumber = a.BatchNumber, qty = take });
                    }
                    if (applied.Count > 0) inv.Items[i].BatchAllocationsJson = System.Text.Json.JsonSerializer.Serialize(applied);
                    continue;
                }
                var productBatches = saleBatches.Where(b => b.ProductId == it.ProductId.Value).ToList();
                if (productBatches.Count == 0) continue;
                var inputs = productBatches.Select(b => new FefoAllocator.BatchInput(
                    b.Id, b.BatchNumber, b.ExpiryDate, b.AvailableQty, b.Blocked, b.Quarantined)).ToList();
                var allocation = FefoAllocator.Allocate(inputs, it.Quantity);
                if (allocation.Allocations.Count == 0) continue;
                foreach (var a in allocation.Allocations)
                {
                    var batch = productBatches.First(b => b.Id == a.BatchId);
                    batch.AvailableQty = Math.Round(batch.AvailableQty - a.Qty, 3);
                }
                inv.Items[i].BatchAllocationsJson = System.Text.Json.JsonSerializer.Serialize(
                    allocation.Allocations.Select(a => new { batchId = a.BatchId, batchNumber = a.BatchNumber, qty = a.Qty }));
            }
        }

        _db.Invoices.Add(inv);
        if (inv.InvoiceType != "delivery-challan")
            await JournalPosting.PostOrReplace(_db, JournalPosting.BuildInvoice(inv), ct);
        var dto = ToDto(inv);
        FinancialIdempotency.Remember(_db, keyHash, "invoice", dto);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var saved = await FinancialIdempotency.ReplayAsync<InvoiceDto>(_db, keyHash, ct);
            if (saved is not null) return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
            // A concurrent create can pass the check above; the unique index is the last guard.
            if (await _db.Invoices.AnyAsync(i => i.InvoiceNumber == invoiceNumber, ct))
                return Conflict(new { error = "Invoice number already exists" });
            throw;
        }
        await _hub.Clients.Group(ErpHub.DeskGroup(_tenants?.TenantKey)).SendAsync("invoiceCreated", new { inv.Id, inv.InvoiceNumber, inv.Total }, ct);
        return CreatedAtAction(nameof(Get), new { id = inv.Id }, dto);
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, [FromQuery] string? force = null, [FromQuery] string? permanent = null, CancellationToken ct = default)
    {
        var inv = await _db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inv is null) return NotFound();

        var sourceId = inv.Id.ToString();
        var dependents = await _db.Invoices
            .Where(i => i.Id != inv.Id && i.Payments.Any(p => p.CreditSourceBillIds != null && p.CreditSourceBillIds.Contains(sourceId)))
            .Select(i => i.InvoiceNumber).ToListAsync(ct);
        var forced = force == "1" || (bool.TryParse(force, out var f) && f);
        if (dependents.Count > 0 && !forced)
            return Conflict(new { error = "client-credit-dependency", dependents });

        await InvoiceTrashService.ApplyStockAsync(_db, inv, restoring: false, ct);
        var permanently = permanent == "1" || (bool.TryParse(permanent, out var p) && p);
        if (inv.InvoiceType != "delivery-challan")
            await JournalPosting.RemoveByRefAsync(_db, $"bill-{inv.InvoiceNumber}", ct);
        if (permanently) _db.Invoices.Remove(inv);
        else { inv.IsTrashed = true; inv.TrashedAtUtc = DateTime.UtcNow; }
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // Rule 46(b) caps the serial at 16 characters: prefix + date + 4 random hex fits.
    // A per-FY consecutive series is still an operator decision (see GST_COMPLIANCE_DESIGN.md).
    private static string NewInvoiceNumber(string prefix) =>
        $"{prefix}-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

    // The calculator already resolves state names/GSTINs; validating with the same helper keeps
    // "unknown state" from silently falling back to intra-state CGST/SGST.
    private static string? ValidateGstStates(CreateInvoiceRequest req)
    {
        static string? Unknown(string? value, string label) =>
            !string.IsNullOrWhiteSpace(value) && InvoiceCalculator.ResolveStateCode(value).Length == 0
                ? $"{label} '{value}' is not a recognised Indian state or GST state code. Use /api/reference/states."
                : null;

        var error = Unknown(req.ProfileState, "Business state")
            ?? Unknown(req.PlaceOfSupply ?? req.ClientState, "Place of supply");
        if (error is not null) return error;

        static string? Mismatch(string? state, string? gstin, string label)
        {
            var stateCode = InvoiceCalculator.ResolveStateCode(state);
            var gstinCode = InvoiceCalculator.ResolveStateCode(gstin);
            return stateCode.Length > 0 && gstinCode.Length > 0 && stateCode != gstinCode
                ? $"{label} and GSTIN belong to different states."
                : null;
        }

        return Mismatch(req.ProfileState, req.ProfileGstin, "Business state")
            ?? Mismatch(req.ClientState, req.ClientGstin, "Client state");
    }

    private static InvoiceDto ToDto(Invoice inv, int attachmentCount = 0) => new(
        inv.Id, inv.InvoiceNumber, inv.InvoiceType, inv.OriginalInvoiceRef, inv.ClientId, inv.ClientNameSnapshot, inv.InvoiceDate, inv.DueDate, inv.Currency, inv.ExchangeRate,
        inv.Subtotal, inv.TotalDiscount, inv.TaxableAmount, inv.Cgst, inv.Sgst, inv.Utgst, inv.Igst, inv.Cess,
        inv.TcsAmount, inv.TdsAmount, inv.RoundOff, inv.InvoiceDiscountAmount, inv.InvoiceDiscountType, inv.InvoiceDiscountValue,
        inv.Total, inv.NetReceivable, inv.TotalTaxAmount, inv.IsInterstate, inv.IsIntraUT, inv.TaxInclusive, inv.PaymentStatus, inv.PaidAmount,
        inv.TaxSchemaVersion, inv.EInvoiceIrn, inv.EInvoiceStatus, inv.EInvoiceAckNo, inv.EInvoiceAckAt, inv.EInvoiceQrPayload, inv.EInvoiceCancelReason, inv.EWayBillNo, inv.EWayBillStatus, inv.EWayBillValidUpto, inv.EWayBillCancelReason, inv.TransportPayloadJson, inv.LutNumberSnapshot,
        inv.Items.Select(i => new InvoiceItemDto(i.Id, i.ProductId, i.ProductNameSnapshot, i.HsnCodeSnapshot, i.Unit, i.Quantity, i.Rate, i.Discount, i.TaxPercent, i.CessPercent, i.Taxable, i.Tax, i.Cess, i.LineTotal, i.BatchAllocationsJson, i.FreeQty, i.SerialNumbersJson)).ToList(),
        attachmentCount, inv.ClientGstinSnapshot, inv.PlaceOfSupply, inv.ReverseCharge);
}


