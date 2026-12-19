using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Department : BaseEntity { public string Name { get; set; } = string.Empty; }
public sealed class Designation : BaseEntity { public string Name { get; set; } = string.Empty; }
public sealed class Shift : BaseEntity { public string Name { get; set; } = string.Empty; public TimeSpan? Start { get; set; } public TimeSpan? End { get; set; } }
public sealed class Holiday : BaseEntity { public DateTime Date { get; set; } = DateTime.UtcNow.Date; public string Name { get; set; } = string.Empty; }

public sealed class Employee : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public decimal MonthlySalary { get; set; }
    public DateTime? Doj { get; set; }
    public bool Active { get; set; } = true;
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public string EmploymentType { get; set; } = string.Empty;
    public string ReportingManager { get; set; } = string.Empty;
}

public sealed class AttendanceRecord : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public string Status { get; set; } = "P"; // P | A | L
}

public sealed class LeaveType : BaseEntity { public string Name { get; set; } = string.Empty; public int DaysPerYear { get; set; } }
public sealed class LeaveRequest : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateTime FromDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime ToDate { get; set; } = DateTime.UtcNow.Date;
    public string Status { get; set; } = "pending"; // pending | approved | rejected
    public string Reason { get; set; } = string.Empty;
}
public sealed class LeaveBalance : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal Balance { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal Accrued { get; set; }
    public decimal CarryForward { get; set; }
    public decimal Used { get; set; }
    public decimal Adjusted { get; set; }
}

public sealed class SalaryComponent : BaseEntity { public string Name { get; set; } = string.Empty; public string Type { get; set; } = "earning"; public decimal DefaultAmount { get; set; } }
public sealed class SalaryStructure : BaseEntity { public string Name { get; set; } = string.Empty; public string ComponentsJson { get; set; } = "[]"; }
public sealed class StatutoryRule : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty; // legacy free-form value
    public string Code { get; set; } = string.Empty; // PF_EMPLOYEE|PF_EMPLOYER|ESI_EMPLOYEE|ESI_EMPLOYER|PT|TDS|LWF
    public decimal Rate { get; set; }
    public decimal Ceiling { get; set; }
    public decimal Threshold { get; set; }
    public decimal FlatAmount { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class PayrollPeriod : BaseEntity
{
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "open"; // open | closed
}

public sealed class PayrollRun : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public Guid PayrollPeriodId { get; set; }
    public string Status { get; set; } = "draft"; // draft | approved | finalized
    public DateTime? ApprovedAt { get; set; }
    public DateTime? FinalizedAt { get; set; }
    public decimal TotalGrossEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPay { get; set; }
}

public sealed class Payslip : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public decimal PaidDays { get; set; }
    public decimal UnpaidDays { get; set; }
    public decimal Gross { get; set; }
    public decimal Deductions { get; set; }
    public decimal Net { get; set; }
    public decimal PfEmployee { get; set; }
    public decimal PfEmployer { get; set; }
    public decimal EsiEmployee { get; set; }
    public decimal EsiEmployer { get; set; }
    public decimal ProfessionalTax { get; set; }
    public decimal Tds { get; set; }
    public decimal OtherDeductions { get; set; }
    public string BreakdownJson { get; set; } = "{}";
}

public sealed class Advance : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public string Status { get; set; } = "pending"; // pending | approved | repaid
    public decimal RepaidAmount { get; set; }
}

public sealed class SalaryPayment : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public Guid EmployeeId { get; set; }
    public Guid? PayrollRunId { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public string Mode { get; set; } = "Bank Transfer";
    public string Method { get; set; } = "Bank Transfer";
    public string ReferenceNo { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public decimal NetPayable { get; set; }
}

public sealed class PayrollSettlement : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public DateTime SeparationDate { get; set; } = DateTime.UtcNow.Date;
    public decimal Amount { get; set; }
    public string Status { get; set; } = "draft";
    public string Note { get; set; } = string.Empty;
}

public sealed class AttendanceLock : BaseEntity
{
    public Guid? EmployeeId { get; set; }
    public DateTime FromDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime ToDate { get; set; } = DateTime.UtcNow.Date;
    public string Reason { get; set; } = string.Empty;
}