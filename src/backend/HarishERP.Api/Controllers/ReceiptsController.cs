using HarishERP.Api.Authorization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Asp.Versioning;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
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
[ApiVersion(1.0)]
[Route("api/receipts")]
[Route("api/v{version:apiVersion}/receipts")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("receipts")]
public sealed class ReceiptsController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IHubContext<ErpHub> _hub;
    private readonly ITenantContext _tenants;
    public ReceiptsController(AppDbContext db, IHubContext<ErpHub> hub, ITenantContext tenants) { _db = db; _hub = hub; _tenants = tenants; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ReceiptDto>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] string? clientName = null, CancellationToken ct = default)
    {
        var q = _db.Receipts.AsQueryable();
        if (!string.IsNullOrWhiteSpace(clientName)) q = q.Where(r => r.ClientName == clientName);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.Date).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<ReceiptDto> { Items = items.Select(ToDto).ToList(), TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpPost]
    public async Task<ActionResult<ReceiptDto>> Create([FromBody] CreateReceiptRequest req, CancellationToken ct)
    {
        var key = Request.Headers["Idempotency-Key"].ToString().Trim();
        if (key.Length == 0) return BadRequest(new { error = "Idempotency-Key header required" });
        if (string.IsNullOrWhiteSpace(req.ClientName)) return BadRequest(new { error = "Client name required" });
        if (req.Amount <= 0) return BadRequest(new { error = "Enter an amount greater than 0" });

        var keyHash = KeyHash(_tenants.TenantKey, User.FindFirst(ClaimTypes.NameIdentifier)?.Value, key);
        var replay = await _db.ReceiptCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == keyHash, ct);
        if (replay is not null) return Replay(replay);

        var r = new Receipt
        {
            Date = req.Date ?? DateTime.UtcNow.Date,
            ReceiptNo = req.ReceiptNo ?? $"RCPT-{Guid.NewGuid().ToString("N")[..8].ToUpper()}",
            ClientName = req.ClientName.Trim(),
            ClientAddress = req.ClientAddress ?? "",
            Amount = req.Amount,
            PaymentMode = (req.PaymentMode ?? "cash").ToLowerInvariant(),
            ReferenceNo = req.ReferenceNo ?? "",
            AgainstInvoice = req.AgainstInvoice,
            InvoiceId = req.InvoiceId,
            BillId = req.BillId,
            Note = req.Note ?? "",
            Currency = req.Currency ?? "INR",
            Source = req.Source ?? "manual"
        };

        // Apply to invoice if linked
        Invoice? inv = null;
        if (r.InvoiceId.HasValue) inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == r.InvoiceId.Value, ct);
        else if (!string.IsNullOrWhiteSpace(r.BillId)) inv = await _db.Invoices.FirstOrDefaultAsync(i => i.InvoiceNumber == r.BillId, ct);
        if (inv is not null && r.Amount > 0)
        {
            var newPaid = inv.PaidAmount + r.Amount;
            var newStatus = newPaid >= inv.Total ? "paid" : (newPaid > 0 ? "partial" : "unpaid");
            inv.PaidAmount = newPaid;
            inv.PaymentStatus = newStatus;
            inv.UpdatedAtUtc = DateTime.UtcNow;
            _db.InvoicePayments.Add(new InvoicePayment { InvoiceId = inv.Id, Amount = r.Amount, PaymentMode = r.PaymentMode, ReferenceNumber = r.ReferenceNo, Notes = r.Note, PaymentDate = r.Date });
            r.InvoiceId = inv.Id;
            r.BillId = inv.InvoiceNumber;
            r.AgainstInvoice = inv.InvoiceNumber;
        }

        var dto = ToDto(r);
        _db.Receipts.Add(r);
        _db.ReceiptCommands.Add(new ReceiptCommand { KeyHash = keyHash, ResultJson = JsonSerializer.Serialize(dto, JsonOptions) });
        await JournalPosting.PostOrReplace(_db, JournalPosting.BuildReceipt(r), ct);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent request with the same key won; return its saved result.
            replay = await _db.ReceiptCommands.AsNoTracking().SingleOrDefaultAsync(c => c.KeyHash == keyHash, ct);
            if (replay is not null) return Replay(replay);
            throw;
        }

        await _hub.Clients.Group(ErpHub.DeskGroup(_tenants.TenantKey)).SendAsync("receiptCreated", new { r.Id, r.Amount }, ct);
        return CreatedAtAction(nameof(List), null, dto);
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var r = await _db.Receipts.FindAsync(new object[] { id }, ct);
        if (r is null) return NotFound();
        if (r.InvoiceId is { } invoiceId)
        {
            var inv = await _db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
            if (inv is not null)
            {
                var payment = await _db.InvoicePayments
                    .Where(p => p.InvoiceId == inv.Id && p.Amount == r.Amount && p.PaymentDate == r.Date)
                    .OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
                if (payment is not null) _db.InvoicePayments.Remove(payment);
                inv.PaidAmount = Math.Max(0, inv.PaidAmount - r.Amount);
                inv.PaymentStatus = inv.PaidAmount >= inv.Total - 0.01m ? "paid" : (inv.PaidAmount > 0 ? "partial" : "unpaid");
                inv.UpdatedAtUtc = DateTime.UtcNow;
            }
        }
        await JournalPosting.RemoveByRefAsync(_db, r.Id.ToString(), ct);
        _db.Receipts.Remove(r);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string KeyHash(string? tenantKey, string? userId, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantKey ?? ""}\u001f{userId ?? ""}\u001f{key}")));

    private ActionResult<ReceiptDto> Replay(ReceiptCommand command)
    {
        var dto = JsonSerializer.Deserialize<ReceiptDto>(command.ResultJson, JsonOptions);
        return dto is null ? Problem("Stored receipt response is invalid") : CreatedAtAction(nameof(List), null, dto);
    }

    private static ReceiptDto ToDto(Receipt r) => new(r.Id, r.Date, r.ReceiptNo, r.ClientName, r.ClientAddress, r.Amount, r.PaymentMode, r.ReferenceNo, r.AgainstInvoice, r.InvoiceId, r.BillId, r.Note, r.Currency, r.Source);
}