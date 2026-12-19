using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
[RequirePermission("report.view")]
[RequireModule("accounting")]
public sealed class AccountingReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    public AccountingReportsController(AppDbContext db) { _db = db; }

    [HttpGet("trial-balance")]
    public async Task<ActionResult<object>> TrialBalance([FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default)
        => Ok(AccountingReports.TrialBalance(await Load(ct), from, to));

    [HttpGet("profit-loss")]
    public async Task<ActionResult<object>> ProfitLoss([FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default)
        => Ok(AccountingReports.ProfitLoss(await Load(ct), from, to));

    [HttpGet("balance-sheet")]
    public async Task<ActionResult<object>> BalanceSheet([FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default)
        => Ok(AccountingReports.BalanceSheet(await Load(ct), from, to));

    [HttpGet("ledger")]
    public async Task<ActionResult<object>> Ledger([FromQuery] string account, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(account)) return BadRequest(new { error = "account is required" });
        return Ok(AccountingReports.AccountLedger(await Load(ct), account, from, to));
    }

    private Task<List<Domain.Entities.JournalEntry>> Load(CancellationToken ct) =>
        _db.JournalEntries.Include(j => j.Lines).AsNoTracking().ToListAsync(ct);
}
