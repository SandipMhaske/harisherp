using System.Security.Claims;
using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Api.Services;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/purchases")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("purchases")]
public sealed class PurchasesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenants;
    public PurchasesController(AppDbContext db, ITenantContext tenants) { _db = db; _tenants = tenants; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var total = await _db.Purchases.CountAsync(ct);
        var items = await _db.Purchases.Include(p => p.Items)
            .OrderByDescending(p => p.Date)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);
        return Ok(new PagedResult<PurchaseDto> { Items = items.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseDto>> Get(Guid id, CancellationToken ct)
    {
        var p = await _db.Purchases.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        return Ok(ToDto(p));
    }

    [HttpPost]
    public async Task<ActionResult<PurchaseDto>> Create([FromBody] CreatePurchaseRequest req, CancellationToken ct)
    {
        var key = FinancialIdempotency.ReadKey(Request);
        if (key is null) return BadRequest(new { error = "Idempotency-Key header required" });
        var keyHash = FinancialIdempotency.Hash(_tenants.TenantKey, ControllerContext?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, "purchase", key);
        var replay = await FinancialIdempotency.ReplayAsync<PurchaseDto>(_db, keyHash, ct);
        if (replay is not null) return CreatedAtAction(nameof(Get), new { id = replay.Id }, replay);

        var supplierGstin = GstinValidator.Normalize(req.SupplierGstin);
        if (supplierGstin.Length > 0 && !GstinValidator.IsValid(supplierGstin))
            return BadRequest(new { error = "Supplier GSTIN is not valid (15 characters, checksum failed)" });

        var status = req.PaymentStatus is "Paid" or "Partial" or "Unpaid" ? req.PaymentStatus! : "Unpaid";
        var p = new Purchase
        {
            Date = req.Date ?? DateTime.UtcNow.Date,
            SupplierName = req.SupplierName ?? "",
            SupplierAddress = req.SupplierAddress ?? "",
            SupplierGstin = supplierGstin,
            InvoiceNumber = req.InvoiceNumber ?? "",
            ApplyRoundOff = req.ApplyRoundOff,
            PricesIncludeTax = req.PricesIncludeTax,
            Interstate = req.Interstate,
            PaymentStatus = status,
            Note = req.Note ?? ""
        };
        foreach (var it in req.Items ?? new())
        {
            p.Items.Add(new PurchaseItem { Name = it.Name, Hsn = it.Hsn ?? "", Quantity = it.Quantity, Rate = it.Rate, TaxPercent = it.TaxPercent, CessPercent = it.CessPercent });
        }
        var totals = PurchaseCalculator.Compute(p.Items.Select(i => (i.Quantity, i.Rate, i.TaxPercent, i.CessPercent)), p.ApplyRoundOff, p.PricesIncludeTax);
        p.TaxableAmount = totals.Taxable;
        p.TotalTax = totals.Tax + totals.Cess;
        p.TotalAmount = totals.FinalTotal;
        p.RoundOff = totals.RoundOff;

        _db.Purchases.Add(p);
        await JournalPosting.PostOrReplace(_db, JournalPosting.BuildPurchase(p), ct);
        var dto = ToDto(p);
        FinancialIdempotency.Remember(_db, keyHash, "purchase", dto);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var saved = await FinancialIdempotency.ReplayAsync<PurchaseDto>(_db, keyHash, ct);
            if (saved is not null) return CreatedAtAction(nameof(Get), new { id = saved.Id }, saved);
            throw;
        }
        return CreatedAtAction(nameof(Get), new { id = p.Id }, dto);
    }

    [HttpPost("{id:guid}/payments")]
    public async Task<IActionResult> AddPayment(Guid id, [FromBody] CreatePurchasePaymentRequest req, CancellationToken ct)
    {
        if (req.Amount <= 0) return BadRequest(new { error = "Payment must have an amount" });
        var p = await _db.Purchases.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();

        var date = (req.Date ?? DateTime.UtcNow.Date).Date;
        var mode = req.Mode ?? "bank transfer";
        var alreadyPaid = await _db.PurchasePayments.Where(x => x.PurchaseId == id).SumAsync(x => x.Amount, ct);
        _db.PurchasePayments.Add(new PurchasePayment { PurchaseId = id, Amount = req.Amount, Mode = mode, Date = date });
        p.PaidAmount = alreadyPaid + req.Amount;
        p.PaymentStatus = p.PaidAmount >= p.TotalAmount - 0.01m ? "Paid" : "Partial";
        p.LastPaymentDate = date;

        await JournalPosting.PostOrReplace(_db, JournalPosting.BuildPurchasePayment(p, req.Amount, mode, date), ct);
        // Keep any procurement order linked to this bill in sync (PO→receive→bill→pay).
        var po = await _db.PurchaseOrders.FirstOrDefaultAsync(o => o.PurchaseId == id, ct);
        if (po is not null && p.PaymentStatus == "Paid") po.Status = "paid";
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, paidAmount = p.PaidAmount, paymentStatus = p.PaymentStatus });
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await _db.Purchases.FindAsync(new object[] { id }, ct);
        if (p is null) return NotFound();
        await JournalPosting.RemoveByRefAsync(_db, p.Id.ToString(), ct);
        await JournalPosting.RemovePurchasePaymentsAsync(_db, p, ct);
        _db.Purchases.Remove(p);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static PurchaseDto ToDto(Purchase p) => new(
        p.Id, p.Date, p.SupplierName, p.SupplierAddress, p.SupplierGstin, p.InvoiceNumber,
        p.TotalAmount, p.TotalTax, p.TaxableAmount, p.ApplyRoundOff, p.RoundOff, p.PricesIncludeTax,
        p.Interstate, p.PaymentStatus, p.Note,
        p.Items.Select(i => new PurchaseItemDto(i.Id, i.Name, i.Hsn, i.Quantity, i.Rate, i.TaxPercent, i.CessPercent)).ToList(),
        p.PaidAmount, p.LastPaymentDate);
}