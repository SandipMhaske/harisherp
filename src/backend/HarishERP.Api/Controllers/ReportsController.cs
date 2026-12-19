using System.Globalization;
using System.Text.RegularExpressions;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
[RequirePermission("report.view")]
[RequireModule("reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReportsController(AppDbContext db) => _db = db;

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var invoiceCount = await _db.Invoices.CountAsync(ct);
        var sales = _db.Invoices.Where(i => i.InvoiceType != "credit-note");
        var totalSales = await sales.SumAsync(i => (decimal?)i.Total, ct) ?? 0m;
        var totalTax = await sales.SumAsync(i => (decimal?)i.TotalTaxAmount, ct) ?? 0m;
        var clientCount = await _db.Clients.CountAsync(ct);
        var productCount = await _db.Products.CountAsync(ct);
        var totalStock = await _db.Products.SumAsync(p => (decimal?)p.Stock, ct) ?? 0m;
        var expenseTotal = await _db.Expenses.SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;
        var receiptTotal = await _db.Receipts.SumAsync(r => (decimal?)r.Amount, ct) ?? 0m;
        return Ok(new { invoiceCount, totalSales, totalTax, clientCount, productCount, totalStock, expenseTotal, receiptTotal });
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> LowStock(CancellationToken ct)
    {
        var rows = await _db.Products
            .Where(p => p.MinStock > 0 && p.Stock <= p.MinStock)
            .OrderBy(p => p.Stock)
            .Select(p => new { p.Id, p.Name, p.Hsn, p.Unit, p.Stock, minStock = p.MinStock, reorderQty = Math.Max(0, p.MinStock - p.Stock) })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("reorder-suggestions")]
    public async Task<IActionResult> ReorderSuggestions(CancellationToken ct)
    {
        var rows = await _db.Products
            .Where(p => p.MinStock > 0 && p.Stock <= p.MinStock)
            .OrderBy(p => p.Stock).ThenBy(p => p.Name)
            .Select(p => new
            {
                productId = p.Id,
                name = p.Name,
                hsn = p.Hsn,
                unit = p.Unit,
                stock = p.Stock,
                minStock = p.MinStock,
                suggestedQty = p.ReorderQty > 0 ? p.ReorderQty : Math.Max(0, p.MinStock - p.Stock),
                valuationMethod = p.ValuationMethod,
                averageCost = p.AverageCost,
                lastPurchasePrice = p.PurchasePrice
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("sales-summary")]
    public async Task<IActionResult> SalesSummary([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Where(i => i.InvoiceType != "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.GroupBy(i => i.InvoiceDate.Date)
            .Select(g => new { date = g.Key, count = g.Count(), total = g.Sum(i => i.Total) })
            .OrderBy(x => x.date).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("gstr1")]
    public async Task<IActionResult> Gstr1([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Include(i => i.Items).Where(i => i.InvoiceType != "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.OrderBy(i => i.InvoiceDate).ToListAsync(ct);
        return Ok(rows.Select(i => new
        {
            i.InvoiceNumber,
            i.InvoiceType,
            i.InvoiceDate,
            i.ClientNameSnapshot,
            i.Total,
            i.TotalTaxAmount,
            i.Cgst,
            i.Sgst,
            i.Igst,
            i.Utgst,
            i.Cess,
            i.IsInterstate,
            items = i.Items.Select(it => new { it.ProductNameSnapshot, it.HsnCodeSnapshot, it.Quantity, it.Rate, it.TaxPercent, it.Taxable, it.Tax, it.Cess, it.LineTotal })
        }));
    }

    [HttpGet("gstr1/json")]
    public async Task<IActionResult> Gstr1Json(
        [FromQuery] string? gstin, [FromQuery] string? fp,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Include(i => i.Items).Where(i => i.InvoiceType == "tax-invoice" || i.InvoiceType == "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.OrderBy(i => i.InvoiceDate).ThenBy(i => i.InvoiceNumber).ToListAsync(ct);
        var clients = await _db.Clients.ToDictionaryAsync(c => c.Id, ct);
        var profile = await _db.BusinessProfiles.FirstOrDefaultAsync(ct);

        var b2b = new Dictionary<string, List<object>>();
        var b2cl = new Dictionary<string, List<object>>();
        var b2cs = new Dictionary<(string Pos, decimal Rate, string Type), (decimal Taxable, decimal Igst, decimal Cgst, decimal Sgst, decimal Cess)>();
        var cdnur = new List<object>();
        decimal gross = 0m;

        foreach (var i in rows)
        {
            var client = i.ClientId.HasValue && clients.TryGetValue(i.ClientId.Value, out var linked) ? linked : null;
            var ctin = string.IsNullOrEmpty(i.ClientGstinSnapshot) ? client?.Gstin ?? "" : i.ClientGstinSnapshot;
            var pos = GetStateCode(string.IsNullOrEmpty(i.PlaceOfSupply) ? client?.State ?? "" : i.PlaceOfSupply);
            var invTyp = InvoiceTypeForGst(i, client);
            if (i.InvoiceType == "tax-invoice") gross += i.Total;

            if (i.InvoiceType == "tax-invoice")
            {
                if (!string.IsNullOrWhiteSpace(ctin))
                {
                    if (!b2b.TryGetValue(ctin, out var invoices))
                    {
                        invoices = new List<object>();
                        b2b[ctin] = invoices;
                    }
                    invoices.Add(new
                    {
                        inum = i.InvoiceNumber,
                        idt = i.InvoiceDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                        val = Round2(i.Total),
                        pos,
                        rchrg = i.ReverseCharge ? "Y" : "N",
                        inv_typ = invTyp,
                        itms = BuildGstItems(i)
                    });
                }
                else if (i.IsInterstate && i.Total > 250000m)
                {
                    // Table 5: unregistered interstate invoices above ₹2.5 lakh are B2CL, not B2CS.
                    if (!b2cl.TryGetValue(pos, out var invoices))
                    {
                        invoices = new List<object>();
                        b2cl[pos] = invoices;
                    }
                    invoices.Add(new
                    {
                        inum = i.InvoiceNumber,
                        idt = i.InvoiceDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                        val = Round2(i.Total),
                        itms = BuildGstItems(i)
                    });
                }
                else
                {
                    foreach (var it in i.Items)
                    {
                        var (iamt, camt, samt) = SplitTax(i.IsInterstate, it.Tax);
                        var key = (pos, it.TaxPercent, i.IsInterstate ? "INTER" : "INTRA");
                        var agg = b2cs.GetValueOrDefault(key);
                        b2cs[key] = (agg.Taxable + it.Taxable, agg.Igst + iamt, agg.Cgst + camt, agg.Sgst + samt, agg.Cess + it.Cess);
                    }
                }
            }
            else if (string.IsNullOrWhiteSpace(ctin))
            {
                // Table 9B: B2C credit notes have no recipient GSTIN, so they go to CDNUR.
                foreach (var it in i.Items)
                {
                    var (iamt, camt, samt) = SplitTax(i.IsInterstate, it.Tax);
                    cdnur.Add(new
                    {
                        typ = i.IsInterstate && i.Total > 250000m ? "B2CL" : "B2CS",
                        nt_num = i.InvoiceNumber,
                        nt_dt = i.InvoiceDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                        val = Round2(i.Total),
                        pos,
                        rt = it.TaxPercent,
                        txval = Round2(it.Taxable),
                        iamt = Round2(iamt),
                        camt = Round2(camt),
                        samt = Round2(samt),
                        csamt = Round2(it.Cess)
                    });
                }
            }
        }

        var (cdnr, firstCtin) = BuildCdnr(rows, clients);
        return Ok(new
        {
            gstin = string.IsNullOrWhiteSpace(gstin) ? profile?.Gstin ?? firstCtin : gstin,
            fp = string.IsNullOrWhiteSpace(fp)
                ? (to ?? from ?? DateTime.UtcNow).ToString("MMyyyy", CultureInfo.InvariantCulture)
                : fp,
            gt = Round2(gross),
            cur_gt = Round2(gross),
            version = "GST3.1.6",
            hash = "hash",
            b2b = b2b.Select(g => new { ctin = g.Key, inv = g.Value }).ToList(),
            b2cl = b2cl.Select(g => new { pos = g.Key, inv = g.Value }).ToList(),
            b2cs = b2cs.Select(g => new
            {
                sply_ty = g.Key.Type,
                pos = g.Key.Pos,
                typ = "OE",
                rt = g.Key.Rate,
                txval = Round2(g.Value.Taxable),
                iamt = Round2(g.Value.Igst),
                camt = Round2(g.Value.Cgst),
                samt = Round2(g.Value.Sgst),
                csamt = Round2(g.Value.Cess)
            }).ToList(),
            cdnr,
            cdnur,
            hsn = new { data = BuildHsn(rows) }
        });
    }

    [HttpGet("gstr1/hsn")]
    public async Task<IActionResult> Gstr1Hsn([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Include(i => i.Items).Where(i => i.InvoiceType == "tax-invoice" || i.InvoiceType == "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.ToListAsync(ct);
        return Ok(new { data = BuildHsn(rows) });
    }

    [HttpGet("gstr1/cdnr")]
    public async Task<IActionResult> Gstr1CreditNotes([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Include(i => i.Items).Where(i => i.InvoiceType == "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.OrderBy(i => i.InvoiceDate).ToListAsync(ct);
        return Ok(rows.Select(i => new
        {
            i.InvoiceNumber,
            i.OriginalInvoiceRef,
            i.InvoiceDate,
            i.ClientNameSnapshot,
            i.Total,
            i.TotalTaxAmount,
            i.Cgst,
            i.Sgst,
            i.Igst,
            i.Utgst,
            i.Cess,
            i.IsInterstate,
            items = i.Items.Select(it => new { it.ProductNameSnapshot, it.HsnCodeSnapshot, it.Quantity, it.Rate, it.TaxPercent, it.Taxable, it.Tax, it.Cess, it.LineTotal })
        }));
    }

    [HttpGet("gstr1/cdnr/json")]
    public async Task<IActionResult> Gstr1CdnrJson(
        [FromQuery] string? gstin, [FromQuery] string? fp, [FromQuery] string? gt, [FromQuery] string? curGt,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.Include(i => i.Items).Where(i => i.InvoiceType == "credit-note").AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.OrderBy(i => i.InvoiceDate).ToListAsync(ct);
        var clients = await _db.Clients.ToDictionaryAsync(c => c.Id, ct);

        var (cdnr, firstCtin) = BuildCdnr(rows, clients);
        var stamp = DateTime.UtcNow.ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        return Ok(new
        {
            gstin = string.IsNullOrEmpty(gstin) ? firstCtin : gstin,
            fp = string.IsNullOrEmpty(fp) ? from?.ToString("MMyyyy", CultureInfo.InvariantCulture) ?? "" : fp,
            gt = string.IsNullOrEmpty(gt) ? stamp : gt,
            cur_gt = string.IsNullOrEmpty(curGt) ? stamp : curGt,
            version = "GST3.1.6",
            hash = "hash",
            cdnr
        });
    }

    [HttpGet("tds-tcs")]
    public async Task<IActionResult> TdsTcs([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var q = _db.Invoices.AsQueryable();
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        var rows = await q.ToListAsync(ct);
        return Ok(new
        {
            tcsTotal = rows.Sum(i => i.TcsAmount),
            tdsTotal = rows.Sum(i => i.TdsAmount),
            count = rows.Count,
            invoices = rows.Select(i => new { i.InvoiceNumber, i.InvoiceDate, i.TcsAmount, i.TdsAmount, i.Total })
        });
    }

    [HttpGet("gstr3b")]
    public async Task<IActionResult> Gstr3b([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var invoices = await InRange(_db.Invoices.AsNoTracking(), from, to).ToListAsync(ct);
        var purchases = await InRange(_db.Purchases.AsNoTracking(), from, to).ToListAsync(ct);
        var outward = invoices.Where(i => i.InvoiceType is "tax-invoice" or "credit-note").ToList();

        decimal taxable = 0m, zeroRated = 0m, nilExempt = 0m;
        decimal igst = 0m, cgst = 0m, sgst = 0m, cess = 0m;
        foreach (var i in outward)
        {
            var sign = i.InvoiceType == "credit-note" ? -1m : 1m;
            if (i.ClientIsSEZ) zeroRated += sign * i.TaxableAmount;
            else if (i.TotalTaxAmount == 0m) nilExempt += sign * i.TaxableAmount;
            else taxable += sign * i.TaxableAmount;

            // Reverse-charge supplies are paid by the recipient; the supplier reports no output tax.
            if (i.ReverseCharge) continue;
            igst += sign * i.Igst;
            cgst += sign * i.Cgst;
            sgst += sign * (i.Sgst + i.Utgst); // UTGST sits in the State/UT column
            cess += sign * i.Cess;
        }

        decimal itcIgst = 0m, itcCgst = 0m, itcSgst = 0m, itcTaxable = 0m;
        foreach (var p in purchases)
        {
            itcTaxable += p.TaxableAmount;
            if (p.Interstate) itcIgst += p.TotalTax;
            else
            {
                var half = Round2(p.TotalTax / 2m);
                itcCgst += half;
                itcSgst += p.TotalTax - half;
            }
        }

        var netIgst = igst - itcIgst;
        var netCgst = cgst - itcCgst;
        var netSgst = sgst - itcSgst;
        var netTotal = netIgst + netCgst + netSgst + cess;
        var creditTotal = Math.Max(0m, -netIgst) + Math.Max(0m, -netCgst) + Math.Max(0m, -netSgst);

        return Ok(new
        {
            from,
            to,
            outwardSupplies = new
            {
                taxable = Round2(taxable),
                zeroRated = Round2(zeroRated),
                nilExempt = Round2(nilExempt),
                igst = Round2(igst),
                cgst = Round2(cgst),
                sgst = Round2(sgst),
                cess = Round2(cess),
                totalTax = Round2(igst + cgst + sgst + cess)
            },
            creditNotes = new
            {
                count = outward.Count(i => i.InvoiceType == "credit-note"),
                taxable = Round2(outward.Where(i => i.InvoiceType == "credit-note").Sum(i => i.TaxableAmount))
            },
            itc = new
            {
                taxable = Round2(itcTaxable),
                igst = Round2(itcIgst),
                cgst = Round2(itcCgst),
                sgst = Round2(itcSgst),
                cess = 0m, // Purchase bills do not store cess separately.
                total = Round2(itcIgst + itcCgst + itcSgst)
            },
            reverseCharge = new { taxable = 0m, tax = 0m },
            netPayable = new
            {
                igst = Round2(Math.Max(0m, netIgst)),
                cgst = Round2(Math.Max(0m, netCgst)),
                sgst = Round2(Math.Max(0m, netSgst)),
                cess = Round2(Math.Max(0m, cess)),
                total = Round2(Math.Max(0m, netTotal))
            },
            itcCarryForward = new
            {
                igst = Round2(Math.Max(0m, -netIgst)),
                cgst = Round2(Math.Max(0m, -netCgst)),
                sgst = Round2(Math.Max(0m, -netSgst)),
                total = Round2(creditTotal)
            },
            invoiceCount = outward.Count(i => i.InvoiceType == "tax-invoice"),
            purchaseCount = purchases.Count,
            notes = new[]
            {
                "ITC is as per purchase books; upload the GSTR-2B file on this page to reconcile eligible ITC.",
                "Reverse-charge inward supplies are not recorded on purchase bills, so 3.1(d) is zero.",
                "Working sheet only: numbers must be reviewed before filing on the GST portal."
            }
        });
    }

    [HttpGet("gstr9")]
    public async Task<IActionResult> Gstr9([FromQuery] string? fy, CancellationToken ct)
    {
        var (start, end, label) = FinancialYear(fy);
        var invoices = await _db.Invoices.AsNoTracking()
            .Where(i => i.InvoiceDate >= start && i.InvoiceDate <= end).ToListAsync(ct);
        var purchases = await _db.Purchases.AsNoTracking()
            .Where(p => p.Date >= start && p.Date <= end).ToListAsync(ct);
        var outward = invoices.Where(i => i.InvoiceType is "tax-invoice" or "credit-note").ToList();

        decimal taxable = 0m, igst = 0m, cgst = 0m, sgst = 0m, cess = 0m;
        foreach (var i in outward)
        {
            var sign = i.InvoiceType == "credit-note" ? -1m : 1m;
            taxable += sign * i.TaxableAmount;
            igst += sign * i.Igst;
            cgst += sign * i.Cgst;
            sgst += sign * (i.Sgst + i.Utgst);
            cess += sign * i.Cess;
        }

        decimal itcIgst = 0m, itcCgst = 0m, itcSgst = 0m;
        foreach (var p in purchases)
        {
            if (p.Interstate) itcIgst += p.TotalTax;
            else
            {
                var half = Round2(p.TotalTax / 2m);
                itcCgst += half;
                itcSgst += p.TotalTax - half;
            }
        }

        return Ok(new
        {
            fy = label,
            from = start,
            to = end,
            outward = new
            {
                taxable = Round2(taxable),
                igst = Round2(igst),
                cgst = Round2(cgst),
                sgst = Round2(sgst),
                cess = Round2(cess),
                totalTax = Round2(igst + cgst + sgst + cess)
            },
            itc = new
            {
                igst = Round2(itcIgst),
                cgst = Round2(itcCgst),
                sgst = Round2(itcSgst),
                total = Round2(itcIgst + itcCgst + itcSgst)
            },
            taxPaid = new
            {
                igst = Round2(Math.Max(0m, igst - itcIgst)),
                cgst = Round2(Math.Max(0m, cgst - itcCgst)),
                sgst = Round2(Math.Max(0m, sgst - itcSgst)),
                total = Round2(Math.Max(0m, igst - itcIgst) + Math.Max(0m, cgst - itcCgst) + Math.Max(0m, sgst - itcSgst))
            },
            counts = new
            {
                invoices = outward.Count(i => i.InvoiceType == "tax-invoice"),
                creditNotes = outward.Count(i => i.InvoiceType == "credit-note"),
                purchases = purchases.Count
            },
            note = "Annual working summary derived from books; it is not the GST portal GSTR-9 JSON."
        });
    }

    private static IQueryable<Invoice> InRange(IQueryable<Invoice> q, DateTime? from, DateTime? to)
    {
        if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
        if (to.HasValue) q = q.Where(i => i.InvoiceDate <= to.Value.Date);
        return q;
    }

    private static IQueryable<Purchase> InRange(IQueryable<Purchase> q, DateTime? from, DateTime? to)
    {
        if (from.HasValue) q = q.Where(p => p.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(p => p.Date <= to.Value.Date);
        return q;
    }

    private static (DateTime Start, DateTime End, string Label) FinancialYear(string? fy)
    {
        var today = DateTime.UtcNow.Date;
        var startYear = today.Month >= 4 ? today.Year : today.Year - 1;
        if (!string.IsNullOrWhiteSpace(fy))
        {
            var match = Regex.Match(fy, @"\d{4}");
            if (match.Success && int.TryParse(match.Value, out var year) && year is > 2000 and < 2100)
                startYear = year;
        }
        return (new DateTime(startYear, 4, 1), new DateTime(startYear + 1, 3, 31),
            $"{startYear}-{(startYear + 1) % 100:00}");
    }

    private static List<object> BuildGstItems(Invoice i) =>
        i.Items.GroupBy(it => it.TaxPercent).OrderBy(g => g.Key).Select((g, idx) =>
        {
            var (iamt, camt, samt) = SplitTax(i.IsInterstate, g.Sum(x => x.Tax));
            return (object)new
            {
                num = idx + 1,
                itm_det = new
                {
                    rt = g.Key,
                    txval = Round2(g.Sum(x => x.Taxable)),
                    iamt = Round2(iamt),
                    camt = Round2(camt),
                    samt = Round2(samt),
                    csamt = Round2(g.Sum(x => x.Cess))
                }
            };
        }).ToList();

    private static (decimal Igst, decimal Cgst, decimal Sgst) SplitTax(bool interstate, decimal tax)
    {
        if (interstate) return (tax, 0m, 0m);
        var halfPaise = Math.Round(tax * 100m, MidpointRounding.AwayFromZero) / 2m;
        // UTGST folds into samt for the GSTN payload.
        return (0m, Math.Floor(halfPaise) / 100m, Math.Ceiling(halfPaise) / 100m);
    }

    private static string InvoiceTypeForGst(Invoice i, Client? client)
    {
        if (!i.ClientIsSEZ) return "R";
        var hasLut = client is not null && !string.IsNullOrWhiteSpace(client.LutNumber)
            && (client.LutValidUpto is null || client.LutValidUpto.Value.Date >= i.InvoiceDate.Date);
        return hasLut ? "SEZWP" : "SEWP";
    }

    private static string Uqc(string? unit) => (unit ?? "").Trim().ToLowerInvariant() switch
    {
        "kg" or "kgs" or "kilogram" => "KGS",
        "g" or "gm" or "gram" => "GRM",
        "l" or "ltr" or "litre" or "liter" => "LTR",
        "ml" or "millilitre" => "MLT",
        "m" or "mtr" or "metre" or "meter" => "MTR",
        "box" => "BOX",
        "dozen" or "doz" => "DOZ",
        "pack" or "packet" => "PAC",
        "pair" => "PAR",
        "roll" => "ROL",
        _ => "OTH" // pcs/nos/unit/blank all fall here; the portal accepts OTH.
    };

    private static List<object> BuildHsn(IEnumerable<Invoice> rows)
    {
        var hsn = new Dictionary<(string Hsn, string Uqc, decimal Rate), (decimal Qty, decimal Taxable, decimal Igst, decimal Cgst, decimal Sgst, decimal Cess)>();
        foreach (var i in rows)
        {
            var sign = i.InvoiceType == "credit-note" ? -1m : 1m;
            foreach (var it in i.Items)
            {
                var (iamt, camt, samt) = SplitTax(i.IsInterstate, it.Tax);
                var key = (string.IsNullOrWhiteSpace(it.HsnCodeSnapshot) ? "OTH" : it.HsnCodeSnapshot.Trim(), Uqc(it.Unit), it.TaxPercent);
                var agg = hsn.GetValueOrDefault(key);
                hsn[key] = (agg.Qty + sign * it.Quantity, agg.Taxable + sign * it.Taxable,
                    agg.Igst + sign * iamt, agg.Cgst + sign * camt, agg.Sgst + sign * samt, agg.Cess + sign * it.Cess);
            }
        }
        return hsn.Select((g, idx) => (object)new
        {
            num = idx + 1,
            hsn_sc = g.Key.Hsn,
            uqc = g.Key.Uqc,
            qty = Round2(g.Value.Qty),
            txval = Round2(g.Value.Taxable),
            iamt = Round2(g.Value.Igst),
            camt = Round2(g.Value.Cgst),
            samt = Round2(g.Value.Sgst),
            csamt = Round2(g.Value.Cess),
            rt = g.Key.Rate
        }).ToList();
    }

    private static (List<object> Cdnr, string FirstCtin) BuildCdnr(
        IEnumerable<Invoice> rows, IReadOnlyDictionary<Guid, Client> clients)
    {
        var groups = new Dictionary<string, List<object>>();
        var firstCtin = "";
        foreach (var i in rows.Where(r => r.InvoiceType == "credit-note"))
        {
            var client = i.ClientId.HasValue && clients.TryGetValue(i.ClientId.Value, out var linked) ? linked : null;
            var ctin = string.IsNullOrEmpty(i.ClientGstinSnapshot) ? client?.Gstin ?? "" : i.ClientGstinSnapshot;
            if (string.IsNullOrWhiteSpace(ctin)) continue; // legacy CDNR skips notes without a GSTIN
            if (firstCtin.Length == 0) firstCtin = ctin;
            if (!groups.TryGetValue(ctin, out var notes))
            {
                notes = new List<object>();
                groups[ctin] = notes;
            }

            var posInput = string.IsNullOrEmpty(i.PlaceOfSupply) ? client?.State ?? "" : i.PlaceOfSupply;
            notes.Add(new
            {
                ntty = "C",
                nt_num = i.InvoiceNumber,
                nt_dt = i.InvoiceDate.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                val = Round2(i.Total),
                pos = GetStateCode(posInput),
                rchrg = i.ReverseCharge ? "Y" : "N",
                inv_typ = InvoiceTypeForGst(i, client),
                itms = BuildGstItems(i)
            });
        }
        return (groups.Select(g => (object)new { ctin = g.Key, nt = g.Value }).ToList(), firstCtin);
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static readonly Dictionary<string, string> GstStateCodes = new(StringComparer.Ordinal)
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
        ["telangana"] = "36", ["ladakh"] = "38",
    };

    private static readonly Dictionary<string, string> LegacyStateCodeMap = new(StringComparer.Ordinal)
    {
        ["28"] = "37", ["25"] = "26"
    };

    // Ported verbatim from the legacy getStateCode(): GSTIN prefix wins, then state name.
    private static string GetStateCode(string? stateOrGstin)
    {
        if (string.IsNullOrEmpty(stateOrGstin)) return "";
        var s = stateOrGstin.Trim();
        if (Regex.IsMatch(s, @"^\d{2}[A-Z0-9]{13}$", RegexOptions.IgnoreCase))
        {
            var prefix = s[..2];
            return LegacyStateCodeMap.TryGetValue(prefix, out var mapped) ? mapped : prefix;
        }
        var code = GstStateCodes.TryGetValue(s.ToLowerInvariant(), out var found) ? found : "";
        return LegacyStateCodeMap.TryGetValue(code, out var normalized) ? normalized : code;
    }
}