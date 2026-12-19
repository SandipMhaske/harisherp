using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

public static class LeavePolicy
{
    public static async Task<(LeaveRequest? Request, string? Error)> PrepareCreateAsync(
        AppDbContext db, LeaveRequest req, HrPolicy policy, CancellationToken ct)
    {
        if (req.EmployeeId == Guid.Empty || req.LeaveTypeId == Guid.Empty)
            return (null, "Employee and leave type are required.");

        var from = req.FromDate == default ? DateTime.UtcNow.Date : req.FromDate.Date;
        var to = req.ToDate == default ? from : req.ToDate.Date;
        if (to < from) return (null, "To date must be on or after from date.");
        if (from.Year != to.Year) return (null, "Leave request cannot span calendar years; split it by year.");

        if (policy.MinNoticeDays > 0 && from < DateTime.UtcNow.Date.AddDays(policy.MinNoticeDays))
            return (null, $"Leave must be requested at least {policy.MinNoticeDays} day(s) in advance.");

        var days = await CountDaysAsync(db, from, to, policy, ct);
        if (days > policy.MaxConsecutiveLeaveDays)
            return (null, $"Leave request exceeds the {policy.MaxConsecutiveLeaveDays}-day per-request limit.");

        var overlaps = await db.LeaveRequests.AnyAsync(l =>
            l.EmployeeId == req.EmployeeId &&
            (l.Status == "pending" || l.Status == "approved") &&
            l.FromDate <= to && l.ToDate >= from, ct);
        if (overlaps) return (null, "Leave request overlaps an existing pending or approved request.");

        return (new LeaveRequest
        {
            EmployeeId = req.EmployeeId,
            LeaveTypeId = req.LeaveTypeId,
            FromDate = from,
            ToDate = to,
            Status = "pending",
            Reason = (req.Reason ?? "").Trim()
        }, null);
    }

    public static async Task<decimal> CountDaysAsync(
        AppDbContext db, DateTime from, DateTime to, HrPolicy policy, CancellationToken ct)
    {
        if (!policy.ExcludeWeekendsAndHolidays) return (to - from).Days + 1;

        var holidays = await db.Holidays
            .Where(h => h.Date >= from && h.Date <= to)
            .Select(h => h.Date)
            .ToListAsync(ct);
        var closed = holidays.Select(h => h.Date).ToHashSet();
        var days = 0;
        for (var date = from; date <= to; date = date.AddDays(1))
            if (date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !closed.Contains(date))
                days++;
        return days;
    }

    // When a balance row exists it is authoritative: approval fails on shortage and deducts used days.
    public static async Task<string?> ConsumeBalanceAsync(
        AppDbContext db, LeaveRequest request, HrPolicy policy, CancellationToken ct)
    {
        if (!policy.TrackLeaveBalance) return null;

        var balance = await db.LeaveBalances.FirstOrDefaultAsync(b =>
            b.EmployeeId == request.EmployeeId &&
            b.LeaveTypeId == request.LeaveTypeId &&
            b.Year == request.FromDate.Year, ct);
        if (balance is null) return null;

        var days = await CountDaysAsync(db, request.FromDate.Date, request.ToDate.Date, policy, ct);
        if (balance.Balance < days)
            return $"Insufficient leave balance ({balance.Balance:0.##} available, {days:0.##} requested).";

        balance.Used += days;
        balance.Balance = balance.OpeningBalance + balance.Accrued + balance.CarryForward + balance.Adjusted - balance.Used;
        return null;
    }
}
