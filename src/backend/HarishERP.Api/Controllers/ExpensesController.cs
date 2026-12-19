using HarishERP.Api.Authorization;
using System.Security.Claims;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Api.Hubs;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/expenses")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("accounting")]
public sealed class ExpensesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<ErpHub> _hub;
    private readonly ITenantContext _tenants;
    public ExpensesController(AppDbContext db, IHubContext<ErpHub> hub, ITenantContext tenants) { _db = db; _hub = hub; _tenants = tenants; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<ExpenseDto>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        var total = await _db.Expenses.CountAsync(ct);
        var items = await _db.Expenses.OrderByDescending(e => e.Date).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var ids = items.Select(e => e.Id).ToList();
        var attachments = await _db.Attachments.AsNoTracking()
            .Where(a => a.OwnerType == "expense" && ids.Contains(a.OwnerId))
            .GroupBy(a => a.OwnerId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        return Ok(new PagedResult<ExpenseDto>
        {
            Items = items.Select(e => ToDto(e, attachments.GetValueOrDefault(e.Id))).ToList(),
            TotalCount = total, Page = page, PageSize = pageSize
        });
    }

    [HttpPost]
    public async Task<ActionResult<ExpenseDto>> Create([FromBody] CreateExpenseRequest req, CancellationToken ct)
    {
        var key = FinancialIdempotency.ReadKey(Request);
        if (key is null) return BadRequest(new { error = "Idempotency-Key header required" });
        var keyHash = FinancialIdempotency.Hash(_tenants.TenantKey, ControllerContext?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value, "expense", key);
        var replay = await FinancialIdempotency.ReplayAsync<ExpenseDto>(_db, keyHash, ct);
        if (replay is not null) return CreatedAtAction(nameof(List), null, replay);

        var e = new Expense
        {
            Date = req.Date ?? DateTime.UtcNow.Date,
            Description = req.Description ?? "",
            Category = req.Category ?? "",
            Amount = req.Amount,
            GstAmount = req.GstAmount,
            GstPercent = req.GstPercent,
            VendorName = req.VendorName ?? "",
            VendorGstin = req.VendorGstin ?? "",
            InvoiceNo = req.InvoiceNo ?? "",
            PaymentMode = req.PaymentMode ?? "Cash",
            Interstate = req.Interstate,
            Note = req.Note ?? ""
        };
        _db.Expenses.Add(e);
        await JournalPosting.PostOrReplace(_db, JournalPosting.BuildExpense(e), ct);
        var dto = ToDto(e);
        FinancialIdempotency.Remember(_db, keyHash, "expense", dto);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var saved = await FinancialIdempotency.ReplayAsync<ExpenseDto>(_db, keyHash, ct);
            if (saved is not null) return CreatedAtAction(nameof(List), null, saved);
            throw;
        }
        await _hub.Clients.Group(ErpHub.DeskGroup(_tenants.TenantKey)).SendAsync("expenseCreated", new { e.Id, e.Amount }, ct);
        return CreatedAtAction(nameof(List), null, dto);
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var e = await _db.Expenses.FindAsync(new object[] { id }, ct);
        if (e is null) return NotFound();
        var attachments = await _db.Attachments
            .Where(a => a.OwnerType == "expense" && a.OwnerId == id).ToListAsync(ct);
        _db.Attachments.RemoveRange(attachments);
        await JournalPosting.RemoveByRefAsync(_db, e.Id.ToString(), ct);
        _db.Expenses.Remove(e);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ExpenseDto ToDto(Expense e, int attachmentCount = 0) => new(e.Id, e.Date, e.Description, e.Category, e.Amount, e.GstAmount, e.GstPercent, e.VendorName, e.VendorGstin, e.InvoiceNo, e.PaymentMode, e.Interstate, e.Note, attachmentCount);
}