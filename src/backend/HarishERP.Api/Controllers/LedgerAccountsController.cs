using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

// Chart of accounts master. Journal lines keep their account code string; this table gives
// the code a name, a type and a group so reports stop depending on free-text agreement.
[ApiController]
[Route("api/accounts")]
[Authorize]
[RequireModule("accounting")]
public sealed class LedgerAccountsController : ControllerBase
{
    private static readonly HashSet<string> Types = ["asset", "liability", "equity", "income", "expense"];

    private readonly AppDbContext _db;
    public LedgerAccountsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<LedgerAccountDto>>> List(
        [FromQuery] string? search = null, [FromQuery] bool? active = null, CancellationToken ct = default)
    {
        var query = _db.LedgerAccounts.AsQueryable();
        if (active is not null) query = query.Where(a => a.IsActive == active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            query = query.Where(a => a.Code.Contains(s) || a.Name.ToLower().Contains(s));
        }

        return Ok(await query.OrderBy(a => a.Code)
            .Select(a => new LedgerAccountDto(a.Id, a.Code, a.Name, a.Type, a.GroupCode, a.IsGroup, a.IsActive))
            .ToListAsync(ct));
    }

    [HttpPost]
    [Authorize(Roles = "Owner,Admin,Accountant")]
    public async Task<ActionResult<LedgerAccountDto>> Create(
        [FromBody] SaveLedgerAccountRequest req, CancellationToken ct)
    {
        var error = Validate(req);
        if (error is not null) return BadRequest(new { error });
        if (await _db.LedgerAccounts.AnyAsync(a => a.Code == req.Code.Trim(), ct))
            return Conflict(new { error = "An account with this code already exists" });

        var account = new LedgerAccount
        {
            Code = req.Code.Trim(),
            Name = req.Name.Trim(),
            Type = req.Type.Trim().ToLowerInvariant(),
            GroupCode = string.IsNullOrWhiteSpace(req.GroupCode) ? null : req.GroupCode.Trim(),
            IsGroup = req.IsGroup,
            IsActive = req.IsActive
        };
        _db.LedgerAccounts.Add(account);
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(account));
    }

    // The code is immutable: journal lines reference it as a string.
    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Owner,Admin,Accountant")]
    public async Task<ActionResult<LedgerAccountDto>> Update(
        Guid id, [FromBody] SaveLedgerAccountRequest req, CancellationToken ct)
    {
        var account = await _db.LedgerAccounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account is null) return NotFound();

        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        if (!Types.Contains(req.Type.Trim().ToLowerInvariant()))
            return BadRequest(new { error = "Type must be asset, liability, equity, income or expense" });

        account.Name = req.Name.Trim();
        account.Type = req.Type.Trim().ToLowerInvariant();
        account.GroupCode = string.IsNullOrWhiteSpace(req.GroupCode) ? null : req.GroupCode.Trim();
        account.IsGroup = req.IsGroup;
        account.IsActive = req.IsActive;
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(account));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var account = await _db.LedgerAccounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account is null) return NotFound();
        account.IsActive = false;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    // Accepts the legacy chart-of-accounts shape. Existing codes are left untouched, so a
    // re-import never overwrites an edited account.
    [HttpPost("import")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Import([FromBody] ImportAccountsRequest req, CancellationToken ct)
    {
        if (req.Accounts is null || req.Accounts.Count == 0)
            return BadRequest(new { error = "No accounts supplied" });

        var existing = await _db.LedgerAccounts.Select(a => a.Code).ToListAsync(ct);
        var codes = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var inserted = 0;
        var skipped = 0;

        foreach (var a in req.Accounts)
        {
            var code = (a.Code ?? string.Empty).Trim();
            var type = (a.Type ?? "asset").Trim().ToLowerInvariant();
            if (code.Length == 0 || string.IsNullOrWhiteSpace(a.Name) || !Types.Contains(type))
            {
                skipped++;
                continue;
            }
            if (!codes.Add(code)) { skipped++; continue; }

            _db.LedgerAccounts.Add(new LedgerAccount
            {
                Code = code,
                Name = a.Name.Trim(),
                Type = type,
                GroupCode = string.IsNullOrWhiteSpace(a.Group) ? null : a.Group.Trim(),
                IsGroup = a.IsGroup,
                IsActive = true
            });
            inserted++;
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { inserted, skipped });
    }

    private static string? Validate(SaveLedgerAccountRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return "Code required";
        if (string.IsNullOrWhiteSpace(req.Name)) return "Name required";
        if (!Types.Contains(req.Type.Trim().ToLowerInvariant()))
            return "Type must be asset, liability, equity, income or expense";
        return null;
    }

    private static LedgerAccountDto ToDto(LedgerAccount a) =>
        new(a.Id, a.Code, a.Name, a.Type, a.GroupCode, a.IsGroup, a.IsActive);
}
