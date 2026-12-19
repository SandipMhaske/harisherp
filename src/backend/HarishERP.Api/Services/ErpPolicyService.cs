using System.Globalization;
using System.Text.Json;
using HarishERP.Application.DTOs;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

/// <summary>
/// Corporate-friendly policy defaults. Tenants can override any key through the scoped
/// configuration table (Owner/Admin), with platform values and hard-coded defaults as fallback.
/// </summary>
public sealed record HrPolicy(
    int MaxConsecutiveLeaveDays,
    int MinNoticeDays,
    bool TrackLeaveBalance,
    bool ExcludeWeekendsAndHolidays,
    bool EnforceAttendanceLocks,
    int MaxBackdateAttendanceDays,
    bool RequireApprovedAdvanceForRepayment,
    int MaxOutstandingAdvancesPerEmployee,
    decimal MaxAdvancePercentOfMonthlySalary,
    bool RequireSubmittedRunBeforeApproval)
{
    public static readonly HrPolicy Default = new(
        MaxConsecutiveLeaveDays: 30,
        MinNoticeDays: 0,
        TrackLeaveBalance: true,
        ExcludeWeekendsAndHolidays: true,
        EnforceAttendanceLocks: true,
        MaxBackdateAttendanceDays: 0,
        RequireApprovedAdvanceForRepayment: true,
        MaxOutstandingAdvancesPerEmployee: 2,
        MaxAdvancePercentOfMonthlySalary: 0m,
        RequireSubmittedRunBeforeApproval: false);
}

public sealed record ErpPolicySnapshot(HrPolicy Hr);

public interface IErpPolicyService
{
    Task<ErpPolicySnapshot> GetAsync(CancellationToken ct = default);
}

public static class ErpPolicies
{
    public const string LeaveMaxConsecutiveDays = "hr.leave.maxConsecutiveDays";
    public const string LeaveMinNoticeDays = "hr.leave.minNoticeDays";
    public const string LeaveTrackBalance = "hr.leave.trackBalance";
    public const string LeaveExcludeWeekendsAndHolidays = "hr.leave.excludeWeekendsAndHolidays";
    public const string AttendanceEnforceLocks = "hr.attendance.enforceLocks";
    public const string AttendanceMaxBackdateDays = "hr.attendance.maxBackdateDays";
    public const string AdvanceRequireApprovedForRepayment = "hr.advance.requireApprovedForRepayment";
    public const string AdvanceMaxOutstandingPerEmployee = "hr.advance.maxOutstandingPerEmployee";
    public const string AdvanceMaxPercentOfMonthlySalary = "hr.advance.maxPercentOfMonthlySalary";
    public const string PayrollRequireSubmittedBeforeApproval = "payroll.requireSubmittedBeforeApproval";

    public static readonly ErpPolicySnapshot Defaults = From(null);

    // Keys are also seeded as platform defaults so the admin Configuration screen can override them.
    public static readonly (string Key, object Value)[] PlatformDefaults =
    [
        (LeaveMaxConsecutiveDays, 30),
        (LeaveMinNoticeDays, 0),
        (LeaveTrackBalance, true),
        (LeaveExcludeWeekendsAndHolidays, true),
        (AttendanceEnforceLocks, true),
        (AttendanceMaxBackdateDays, 0),
        (AdvanceRequireApprovedForRepayment, true),
        (AdvanceMaxOutstandingPerEmployee, 2),
        (AdvanceMaxPercentOfMonthlySalary, 0m),
        (PayrollRequireSubmittedBeforeApproval, false)
    ];

    public static ErpPolicySnapshot From(IReadOnlyDictionary<string, ConfigurationValueDto>? values)
    {
        var hr = new HrPolicy(
            MaxConsecutiveLeaveDays: GetInt(values, LeaveMaxConsecutiveDays, HrPolicy.Default.MaxConsecutiveLeaveDays, 1, 365),
            MinNoticeDays: GetInt(values, LeaveMinNoticeDays, HrPolicy.Default.MinNoticeDays, 0, 365),
            TrackLeaveBalance: GetBool(values, LeaveTrackBalance, HrPolicy.Default.TrackLeaveBalance),
            ExcludeWeekendsAndHolidays: GetBool(values, LeaveExcludeWeekendsAndHolidays, HrPolicy.Default.ExcludeWeekendsAndHolidays),
            EnforceAttendanceLocks: GetBool(values, AttendanceEnforceLocks, HrPolicy.Default.EnforceAttendanceLocks),
            MaxBackdateAttendanceDays: GetInt(values, AttendanceMaxBackdateDays, HrPolicy.Default.MaxBackdateAttendanceDays, 0, 3650),
            RequireApprovedAdvanceForRepayment: GetBool(values, AdvanceRequireApprovedForRepayment, HrPolicy.Default.RequireApprovedAdvanceForRepayment),
            MaxOutstandingAdvancesPerEmployee: GetInt(values, AdvanceMaxOutstandingPerEmployee, HrPolicy.Default.MaxOutstandingAdvancesPerEmployee, 0, 100),
            MaxAdvancePercentOfMonthlySalary: GetDecimal(values, AdvanceMaxPercentOfMonthlySalary, HrPolicy.Default.MaxAdvancePercentOfMonthlySalary, 0m, 1000m),
            RequireSubmittedRunBeforeApproval: GetBool(values, PayrollRequireSubmittedBeforeApproval, HrPolicy.Default.RequireSubmittedRunBeforeApproval));

        return new ErpPolicySnapshot(hr);
    }

    private static bool TryGet(IReadOnlyDictionary<string, ConfigurationValueDto>? values, string key, out JsonElement element)
    {
        element = default;
        if (values is null || !values.TryGetValue(key, out var entry)) return false;
        if (entry.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return false;
        element = entry.Value;
        return true;
    }

    private static bool GetBool(IReadOnlyDictionary<string, ConfigurationValueDto>? values, string key, bool fallback)
    {
        if (!TryGet(values, key, out var e)) return fallback;
        if (e.ValueKind == JsonValueKind.True) return true;
        if (e.ValueKind == JsonValueKind.False) return false;
        if (e.ValueKind == JsonValueKind.String && bool.TryParse(e.GetString(), out var parsed)) return parsed;
        return fallback;
    }

    private static int GetInt(IReadOnlyDictionary<string, ConfigurationValueDto>? values, string key, int fallback, int min, int max)
    {
        if (!TryGet(values, key, out var e)) return fallback;
        int parsed;
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var n)) parsed = n;
        else if (e.ValueKind != JsonValueKind.String || !int.TryParse(e.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) return fallback;
        return Math.Clamp(parsed, min, max);
    }

    private static decimal GetDecimal(IReadOnlyDictionary<string, ConfigurationValueDto>? values, string key, decimal fallback, decimal min, decimal max)
    {
        if (!TryGet(values, key, out var e)) return fallback;
        decimal parsed;
        if (e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out var n)) parsed = n;
        else if (e.ValueKind != JsonValueKind.String || !decimal.TryParse(e.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)) return fallback;
        return Math.Clamp(parsed, min, max);
    }
}

public sealed class ErpPolicyService(
    IConfigurationResolver resolver,
    AppDbContext db,
    ITenantContext tenants,
    IConfiguration configuration) : IErpPolicyService
{
    public async Task<ErpPolicySnapshot> GetAsync(CancellationToken ct = default)
    {
        var companyId = await db.BusinessProfiles.OrderBy(p => p.Id)
            .Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        var context = new ConfigurationContext(
            CountryCode: configuration["Localization:Country"] ?? "IN",
            IndustryKey: configuration["Tenancy:IndustryKey"],
            CompanyId: companyId?.ToString(),
            BranchId: tenants.BranchId,
            UserId: null);
        var values = await resolver.ResolveAsync(context, ct);
        return ErpPolicies.From(values);
    }
}
