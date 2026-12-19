namespace HarishERP.AuthServer.Authorization;

/// <summary>
/// Mirrors <c>HarishERP.Api.Authorization.Permissions</c>. The auth server is a
/// separate solution, so the role-to-permission map is duplicated deliberately;
/// keep both lists identical when a role or permission changes.
/// </summary>
public static class AuthPermissions
{
    public static readonly string[] Roles = ["Owner", "Admin", "HR", "Accountant", "Approver", "Employee", "Staff", "Manager", "Salesman"];

    private static readonly string[] Owner =
    [
        "staff.view", "staff.edit", "staff.delete",
        "attendance.view", "attendance.edit",
        "leave.view", "leave.edit", "leave.apply", "leave.approve",
        "holiday.view", "holiday.edit",
        "shift.view", "shift.edit",
        "department.view", "department.edit",
        "designation.view", "designation.edit",
        "salary.view", "salary.edit",
        "payroll.view", "payroll.prepare", "payroll.approve",
        "advance.view", "advance.record", "advance.approve",
        "payment.view", "payment.record",
        "report.view", "audit.view",
        "gst.view", "gst.edit",
        "sfa.manage", "sfa.view_team", "sfa.self",
        "self.view", "self.leave", "self.payslip", "self.attendance", "self.advance"
    ];

    private static readonly string[] Hr =
    [
        "staff.view", "staff.edit", "staff.delete",
        "attendance.view", "attendance.edit",
        "leave.view", "leave.edit", "leave.apply", "leave.approve",
        "holiday.view", "holiday.edit",
        "shift.view", "shift.edit",
        "department.view", "department.edit",
        "designation.view", "designation.edit",
        "salary.view",
        "payroll.view", "payroll.prepare",
        "advance.view", "advance.approve",
        "payment.view"
    ];

    private static readonly string[] Accountant =
    [
        "staff.view", "attendance.view", "leave.view",
        "holiday.view", "shift.view", "department.view", "designation.view",
        "salary.view", "salary.edit",
        "payroll.view", "payroll.prepare",
        "advance.view", "advance.record",
        "payment.view", "payment.record",
        "report.view", "audit.view",
        "gst.view", "gst.edit"
    ];

    private static readonly string[] Approver =
    [
        "staff.view", "payroll.view", "payroll.approve",
        "advance.view", "advance.approve",
        "report.view", "audit.view"
    ];

    private static readonly string[] Employee =
    [
        "self.view", "self.leave", "self.payslip", "self.attendance", "self.advance"
    ];

    private static readonly string[] Manager =
    [
        "staff.view", "attendance.view", "leave.view", "leave.approve",
        "report.view",
        "sfa.view_team", "sfa.manage",
        "self.view", "self.leave", "self.payslip", "self.attendance", "self.advance"
    ];

    private static readonly string[] Salesman =
    [
        "sfa.self",
        "self.view", "self.leave", "self.payslip", "self.attendance", "self.advance"
    ];

    public static IReadOnlyCollection<string> All => Owner;

    public static IReadOnlyCollection<string> ForRole(string? role) => role?.Trim().ToLowerInvariant() switch
    {
        "owner" or "admin" => Owner,
        "hr" => Hr,
        "accountant" or "staff" => Accountant,
        "approver" => Approver,
        "manager" => Manager,
        "salesman" => Salesman,
        "employee" => Employee,
        _ => Accountant
    };

    public static string Canonical(string? role) => Roles.FirstOrDefault(r =>
        string.Equals(r, role, StringComparison.OrdinalIgnoreCase)) ?? "Staff";
}
