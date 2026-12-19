using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Application.Common;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/journal")]
[Authorize]
[RequireModule("accounting")]
public sealed class JournalController : ControllerBase
{
    private readonly AppDbContext _db;
    public JournalController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<object>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        [FromQuery] string? refType = null, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null,
        CancellationToken ct = default)
    {
        var q = _db.JournalEntries.AsQueryable();
        if (!string.IsNullOrWhiteSpace(refType)) q = q.Where(j => j.RefType == refType);
        if (from.HasValue) q = q.Where(j => j.Date >= from.Value.ToDateTime(TimeOnly.MinValue));
        if (to.HasValue) q = q.Where(j => j.Date <= to.Value.ToDateTime(TimeOnly.MaxValue));
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(j => j.Date).ThenBy(j => j.LegacyId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(j => new { j.Id, j.LegacyId, j.Date, j.Ref, j.RefType, j.Narration, j.TotalDebit, j.TotalCredit })
            .ToListAsync(ct);
        return Ok(new PagedResult<object> { Items = items.Cast<object>().ToList(), TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<object>> Get(Guid id, CancellationToken ct)
    {
        var j = await _db.JournalEntries.Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (j is null) return NotFound();
        return Ok(new
        {
            j.Id, j.LegacyId, j.Date, j.Ref, j.RefType, j.Narration, j.TotalDebit, j.TotalCredit,
            lines = j.Lines.Select(l => new { l.Id, l.Account, l.Debit, l.Credit }).ToList()
        });
    }

    [HttpPost]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<ActionResult<object>> Create([FromBody] CreateJournalRequest req, CancellationToken ct)
    {
        var lines = (req.Lines ?? new List<JournalLineRequest>())
            .Select(l => new JournalLine { Account = l.Account ?? "", Debit = l.Debit, Credit = l.Credit })
            .ToList();
        var dr = lines.Sum(l => l.Debit);
        var cr = lines.Sum(l => l.Credit);
        if (lines.Count == 0 || Math.Abs(dr - cr) > 0.02m)
            return BadRequest(new { error = $"Journal entry is unbalanced: Dr {dr} ≠ Cr {cr}" });

        var entry = new JournalEntry
        {
            Date = req.Date ?? DateTime.UtcNow.Date,
            Ref = req.Ref ?? "",
            RefType = "manual",
            Narration = req.Narration ?? "",
            TotalDebit = dr,
            TotalCredit = cr,
            Lines = lines
        };
        _db.JournalEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return Ok(new { entry.Id, entry.Date, entry.Ref, entry.TotalDebit, entry.TotalCredit });
    }

    [HttpPost("year-end-close")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<IActionResult> YearEndClose([FromBody] YearEndCloseRequest? body, CancellationToken ct)
    {
        var date = body?.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var entries = await _db.JournalEntries.Include(j => j.Lines).AsNoTracking().ToListAsync(ct);
        var closing = JournalPosting.BuildYearEndClosing(entries, date);
        if (closing.Count == 0)
            return Ok(new { success = true, message = "No income or expense balances to close", count = 0 });

        var day = date.ToDateTime(TimeOnly.MinValue);
        if (await _db.JournalEntries.AnyAsync(j => j.RefType == "closing" && j.Date >= day && j.Date < day.AddDays(1), ct))
            return BadRequest(new { error = $"Closing entry already exists for {date:yyyy-MM-dd}. Reverse it first or choose a different date." });

        _db.JournalEntries.AddRange(closing);
        await _db.SaveChangesAsync(ct);
        return Ok(new { success = true, count = closing.Count, date = date.ToString("yyyy-MM-dd") });
    }

    [HttpPost("{id:guid}/reverse")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<ActionResult<object>> Reverse(Guid id, [FromBody] ReverseJournalRequest? body, CancellationToken ct)
    {
        var original = await _db.JournalEntries.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (original is null) return NotFound();
        var reversal = JournalPosting.BuildReversal(original, body?.Date, body?.Narration);
        _db.JournalEntries.Add(reversal);
        await _db.SaveChangesAsync(ct);
        return Ok(new { reversal.Id, reversal.Date, reversal.Ref, reversal.RefType, reversal.TotalDebit, reversal.TotalCredit });
    }

    [HttpPost("opening-balance")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<ActionResult<object>> OpeningBalance([FromBody] OpeningBalanceRequest req, CancellationToken ct)
    {
        var date = req.Date ?? DateTime.UtcNow.Date;
        var lines = (req.Lines ?? new List<JournalLineRequest>())
            .Select(l => new JournalLine { Account = l.Account ?? "", Debit = l.Debit, Credit = l.Credit })
            .ToList();
        if (lines.Count == 0) return BadRequest(new { error = "At least one line is required" });
        var dr = lines.Sum(l => l.Debit);
        var cr = lines.Sum(l => l.Credit);
        if (Math.Abs(dr - cr) > 0.02m)
            return BadRequest(new { error = $"Opening balance is unbalanced: Dr {dr} ≠ Cr {cr}" });
        var entry = JournalPosting.BuildOpeningBalance(lines, date);
        _db.JournalEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return Ok(new { entry.Id, entry.Date, entry.Ref, entry.TotalDebit, entry.TotalCredit });
    }

    [HttpPost("invoice-payment")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<ActionResult<object>> InvoicePayment([FromBody] InvoicePaymentJournalRequest req, CancellationToken ct)
    {
        if (req.Amount <= 0) return BadRequest(new { error = "Amount must be greater than zero" });
        var entry = JournalPosting.BuildInvoicePayment(req.BillId ?? Guid.Empty, req.InvoiceNumber,
            req.ClientName, req.Amount, req.Mode, req.Date ?? DateTime.UtcNow.Date);
        _db.JournalEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return Ok(new { entry.Id, entry.Date, entry.Ref, entry.RefType, entry.TotalDebit, entry.TotalCredit });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var entry = await _db.JournalEntries.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (entry is null) return NotFound();
        _db.JournalLines.RemoveRange(entry.Lines);
        _db.JournalEntries.Remove(entry);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}

public sealed class CreateJournalRequest
{
    public DateTime? Date { get; set; }
    public string? Ref { get; set; }
    public string? Narration { get; set; }
    public List<JournalLineRequest>? Lines { get; set; }
}

public sealed class JournalLineRequest
{
    public string? Account { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}

public sealed class YearEndCloseRequest
{
    public DateOnly? Date { get; set; }
}

public sealed class ReverseJournalRequest
{
    public DateTime? Date { get; set; }
    public string? Narration { get; set; }
}

public sealed class OpeningBalanceRequest
{
    public DateTime? Date { get; set; }
    public List<JournalLineRequest>? Lines { get; set; }
}

public sealed class InvoicePaymentJournalRequest
{
    public Guid? BillId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? ClientName { get; set; }
    public decimal Amount { get; set; }
    public string? Mode { get; set; }
    public DateTime? Date { get; set; }
}
