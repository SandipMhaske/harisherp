using System.Globalization;
using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/payroll-reports")]
[Authorize(Roles = "Owner,Admin,HR,Accountant,Approver")]
[RequireModule("payroll")]
public sealed class PayrollReportsController : ControllerBase
{
    private static readonly string[] PayrollResources =
    [
        "payroll-runs", "payroll-periods", "payslips", "salary-payments",
        "advances", "salary-structures", "statutory-rules", "employees", "attendance-locks"
    ];

    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    public PayrollReportsController(AppDbContext db, ITenantContext tenant) { _db = db; _tenant = tenant; }

    [RequirePermission("report.view")]
    [HttpGet("register")]
    public async Task<IActionResult> Register([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        var start = ParseMonth(from) ?? DateTime.UtcNow.AddDays(-6 * 30);
        var end = ParseMonth(to) ?? DateTime.UtcNow;
        var months = MonthRange(start, end);
        var runs = await FinalizedRuns(months, ct);
        var runIds = runs.Select(r => r.Id).ToHashSet();
        var slips = await _db.Payslips.Where(p => runIds.Contains(p.PayrollRunId)).ToListAsync(ct);
        var employeeIds = await EmployeeIds(ct);

        var rows = runs.SelectMany(r => slips.Where(p => p.PayrollRunId == r.Id).Select(p => new
        {
            month = r.Month,
            runId = string.IsNullOrWhiteSpace(r.LegacyId) ? r.Id.ToString() : r.LegacyId,
            employeeId = EmployeeId(employeeIds, p.EmployeeId),
            employeeName = p.EmployeeName,
            department = p.Department,
            designation = p.Designation,
            paidDays = p.PaidDays,
            unpaidDays = p.UnpaidDays,
            grossEarnings = p.Gross,
            totalDeductions = p.Deductions,
            netPayable = p.Net
        })).ToList();

        return Ok(new
        {
            from = MonthKey(start),
            to = MonthKey(end),
            months,
            rows,
            totals = new
            {
                grossEarnings = Round(rows.Sum(r => r.grossEarnings)),
                totalDeductions = Round(rows.Sum(r => r.totalDeductions)),
                netPayable = Round(rows.Sum(r => r.netPayable))
            }
        });
    }

    [RequirePermission("report.view")]
    [HttpGet("statutory")]
    public async Task<IActionResult> Statutory([FromQuery] string? month, CancellationToken ct)
    {
        var parsed = ParseMonth(month);
        var start = parsed ?? new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var months = new List<string> { MonthKey(start) };
        var runs = await FinalizedRuns(months, ct);
        var runIds = runs.Select(r => r.Id).ToHashSet();
        var slips = await _db.Payslips.Where(p => runIds.Contains(p.PayrollRunId)).ToListAsync(ct);

        var rows = slips
            .Select(p => new
            {
                employee = p.EmployeeName,
                department = p.Department,
                gross = Round(p.Gross),
                pfEmployee = Round(p.PfEmployee),
                pfEmployer = Round(p.PfEmployer),
                esiEmployee = Round(p.EsiEmployee),
                esiEmployer = Round(p.EsiEmployer),
                professionalTax = Round(p.ProfessionalTax),
                tds = Round(p.Tds)
            })
            .OrderBy(r => r.employee)
            .ToList();

        return Ok(new
        {
            month = MonthKey(start),
            rows,
            totals = new
            {
                gross = Round(rows.Sum(r => r.gross)),
                pfEmployee = Round(rows.Sum(r => r.pfEmployee)),
                pfEmployer = Round(rows.Sum(r => r.pfEmployer)),
                esiEmployee = Round(rows.Sum(r => r.esiEmployee)),
                esiEmployer = Round(rows.Sum(r => r.esiEmployer)),
                professionalTax = Round(rows.Sum(r => r.professionalTax)),
                tds = Round(rows.Sum(r => r.tds))
            },
            note = "Challan working sheet only. Employee UAN/ESI numbers are not stored, so this is not an EPFO ECR upload file."
        });
    }

    [RequirePermission("report.view")]
    [HttpGet("departments")]
    public async Task<IActionResult> Departments([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        var start = ParseMonth(from) ?? DateTime.UtcNow.AddDays(-90);
        var end = ParseMonth(to) ?? DateTime.UtcNow;
        var months = MonthRange(start, end);
        var runs = await FinalizedRuns(months, ct);
        var runIds = runs.Select(r => r.Id).ToHashSet();
        var slips = await _db.Payslips.Where(p => runIds.Contains(p.PayrollRunId)).ToListAsync(ct);
        var employeeIds = await EmployeeIds(ct);

        var byDept = new Dictionary<string, DeptBucket>(StringComparer.Ordinal);
        foreach (var run in runs)
        {
            foreach (var slip in slips.Where(p => p.PayrollRunId == run.Id))
            {
                var key = string.IsNullOrWhiteSpace(slip.Department) ? "Unassigned" : slip.Department;
                if (!byDept.TryGetValue(key, out var cur))
                {
                    cur = new DeptBucket { department = key };
                    byDept[key] = cur;
                }
                cur.Headcount.Add(EmployeeId(employeeIds, slip.EmployeeId));
                cur.Months.Add(run.Month);
                cur.Gross += slip.Gross;
                cur.Deductions += slip.Deductions;
                cur.Net += slip.Net;
            }
        }

        var rows = byDept.Values.Select(d => new
        {
            department = d.department,
            headcount = d.Headcount.Count,
            monthsPaid = d.Months.Count,
            grossEarnings = Round(d.Gross),
            totalDeductions = Round(d.Deductions),
            netPayable = Round(d.Net),
            averagePerHead = d.Headcount.Count == 0 ? 0m : Round(d.Net / d.Headcount.Count)
        }).OrderByDescending(r => r.netPayable).ToList();

        return Ok(new { from = MonthKey(start), to = MonthKey(end), rows });
    }

    [RequirePermission("report.view")]
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] string? year, CancellationToken ct)
    {
        var yearValue = int.TryParse(year, NumberStyles.Integer, CultureInfo.InvariantCulture, out var y)
            ? y : DateTime.UtcNow.Year;
        var yearKey = yearValue.ToString(CultureInfo.InvariantCulture);
        // Legacy quirk: the FY boundary uses the current calendar month, not the requested year.
        var fyStart = DateTime.UtcNow.Month >= 4 ? yearValue : yearValue - 1;
        var fyEnd = fyStart + 1;

        var runs = await FinalizedRuns(null, ct);
        var ytd = runs.Where(r => r.Month.StartsWith(yearKey + "-", StringComparison.Ordinal)).ToList();
        var fy = runs.Where(r =>
            (r.Year == fyStart && r.MonthNumber >= 4) || (r.Year == fyEnd && r.MonthNumber <= 3)).ToList();

        return Ok(new
        {
            year = yearKey,
            financialYear = fyStart.ToString(CultureInfo.InvariantCulture) + "-" + fyEnd.ToString(CultureInfo.InvariantCulture),
            ytd = Totals(ytd.Count, ytd.Select(r => r.Gross).Sum(), ytd.Select(r => r.Deductions).Sum(), ytd.Select(r => r.Net).Sum()),
            financialYearTotal = Totals(fy.Count, fy.Select(r => r.Gross).Sum(), fy.Select(r => r.Deductions).Sum(), fy.Select(r => r.Net).Sum())
        });
    }

    [RequirePermission("report.view")]
    [HttpGet("payments")]
    public async Task<IActionResult> Payments([FromQuery] string? month, CancellationToken ct)
    {
        var runs = await FinalizedRuns(null, ct);
        if (!string.IsNullOrWhiteSpace(month)) runs = runs.Where(r => r.Month == month).ToList();
        var runIds = runs.Select(r => r.Id).ToHashSet();
        var slips = await _db.Payslips.Where(p => runIds.Contains(p.PayrollRunId)).ToListAsync(ct);
        var payments = await _db.SalaryPayments.Where(p => p.PayrollRunId.HasValue && runIds.Contains(p.PayrollRunId.Value)).ToListAsync(ct);
        var employeeIds = await EmployeeIds(ct);

        var rows = new List<object>();
        decimal totalNet = 0, totalPaid = 0;
        foreach (var run in runs)
        {
            foreach (var slip in slips.Where(p => p.PayrollRunId == run.Id))
            {
                var mine = payments.Where(p => p.PayrollRunId == run.Id && p.EmployeeId == slip.EmployeeId).ToList();
                var paid = mine.Where(p => p.Status == "paid").Sum(p => p.Amount);
                var failed = mine.Count(p => p.Status == "failed");
                var pending = mine.Count(p => p.Status == "pending" || p.Status == "processing");
                totalNet += slip.Net;
                totalPaid += paid;
                rows.Add(new
                {
                    month = run.Month,
                    runId = string.IsNullOrWhiteSpace(run.LegacyId) ? run.Id.ToString() : run.LegacyId,
                    employeeId = EmployeeId(employeeIds, slip.EmployeeId),
                    employeeName = slip.EmployeeName,
                    netPayable = slip.Net,
                    paid = Round(paid),
                    outstanding = Round(slip.Net - paid),
                    failedCount = failed,
                    pendingCount = pending
                });
            }
        }

        return Ok(new
        {
            month = month ?? "",
            rows,
            totals = new
            {
                netPayable = Round(totalNet),
                paid = Round(totalPaid),
                outstanding = Round(totalNet - totalPaid)
            }
        });
    }

    [RequirePermission("audit.view")]
    [HttpGet("audit")]
    public async Task<IActionResult> Audit([FromQuery] string? from, [FromQuery] string? to, [FromQuery] string? resource, CancellationToken ct)
    {
        var fromDate = ParseDay(from) ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var toDate = ParseDay(to) ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = fromDate.ToDateTime(TimeOnly.MinValue);
        var endExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var tenantKey = _tenant.TenantKey;
        var shared = _tenant.SharedDatabase;
        var query = _db.AuditLogs.Where(a => a.CreatedAtUtc >= start && a.CreatedAtUtc < endExclusive && PayrollResources.Contains(a.Resource)
            && (shared ? a.TenantKey == tenantKey : tenantKey == null || a.TenantKey == null || a.TenantKey == tenantKey));
        if (!string.IsNullOrWhiteSpace(resource)) query = query.Where(a => a.Resource == resource);
        var logs = await query.OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct);

        return Ok(new
        {
            from = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            entries = logs.Select(a => new
            {
                ts = a.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
                method = a.Action,
                action = a.Action,
                path = "",
                resource = a.Resource,
                id = a.EntityId ?? "",
                status = a.StatusCode,
                duration = 0,
                summary = a.Summary ?? "",
                user = a.UserName ?? ""
            })
        });
    }

    private async Task<List<RunRow>> FinalizedRuns(List<string>? months, CancellationToken ct)
    {
        var query = from r in _db.PayrollRuns
                    join p in _db.PayrollPeriods on r.PayrollPeriodId equals p.Id
                    where r.Status == "finalized"
                    orderby r.FinalizedAt, r.Id
                    select new { r, p };
        var rows = await query.ToListAsync(ct);
        return rows.Select(x => new RunRow
        {
            Id = x.r.Id,
            LegacyId = x.r.LegacyId,
            Year = x.p.Year,
            MonthNumber = x.p.Month,
            Month = MonthKey(x.p.Year, x.p.Month),
            Gross = x.r.TotalGrossEarnings,
            Deductions = x.r.TotalDeductions,
            Net = x.r.TotalNetPay
        }).Where(r => months is null || months.Contains(r.Month)).ToList();
    }

    private async Task<Dictionary<Guid, string>> EmployeeIds(CancellationToken ct)
    {
        var employees = await _db.Employees.Select(e => new { e.Id, e.LegacyId }).ToListAsync(ct);
        return employees.ToDictionary(e => e.Id, e => string.IsNullOrWhiteSpace(e.LegacyId) ? e.Id.ToString() : e.LegacyId);
    }

    private static string EmployeeId(Dictionary<Guid, string> map, Guid id) => map.TryGetValue(id, out var value) ? value : id.ToString();

    private static object Totals(int months, decimal gross, decimal deductions, decimal net) => new
    {
        months,
        grossEarnings = Round(gross),
        totalDeductions = Round(deductions),
        netPayable = Round(net)
    };

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static DateTime? ParseMonth(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

    private static DateOnly? ParseDay(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

    private static string MonthKey(DateTime date) => MonthKey(date.Year, date.Month);

    private static string MonthKey(int year, int month) =>
        year.ToString("0000", CultureInfo.InvariantCulture) + "-" + month.ToString("00", CultureInfo.InvariantCulture);

    private static List<string> MonthRange(DateTime start, DateTime end)
    {
        var months = new List<string>();
        var year = start.Year;
        var month = start.Month;
        var endYear = end.Year;
        var endMonth = end.Month;
        while (year < endYear || (year == endYear && month <= endMonth))
        {
            months.Add(MonthKey(year, month));
            month++;
            if (month > 12) { month = 1; year++; }
            if (months.Count > 120) break; // legacy cap
        }
        return months;
    }

    private sealed class RunRow
    {
        public Guid Id { get; init; }
        public string LegacyId { get; init; } = "";
        public int Year { get; init; }
        public int MonthNumber { get; init; }
        public string Month { get; init; } = "";
        public decimal Gross { get; init; }
        public decimal Deductions { get; init; }
        public decimal Net { get; init; }
    }

    private sealed class DeptBucket
    {
        public string department { get; init; } = "";
        public HashSet<string> Headcount { get; } = new();
        public HashSet<string> Months { get; } = new();
        public decimal Gross { get; set; }
        public decimal Deductions { get; set; }
        public decimal Net { get; set; }
    }
}
