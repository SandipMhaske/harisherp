import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { HrService } from '../../hr/hr.service';
import { ReportsService } from '../reports.service';

const HR_REPORTS = [
  { id: 'employee-master', label: 'Employee Master Report' },
  { id: 'daily-attendance', label: 'Daily Attendance Report' },
  { id: 'monthly-attendance', label: 'Monthly Attendance Report' },
  { id: 'leave-balance', label: 'Leave Balance Report' },
  { id: 'leave-utilisation', label: 'Leave Utilisation Report' },
  { id: 'payroll-register', label: 'Monthly Payroll Register' },
  { id: 'salary-expense', label: 'Employee Salary Report' },
  { id: 'dept-salary', label: 'Department-wise Salary Expenses' },
  { id: 'joining-report', label: 'Employee Joining Report' },
  { id: 'exit-report', label: 'Employee Exit Report' }
];

const PAYROLL_REPORTS = [
  { id: 'payroll-report-register', label: 'Payroll Register' },
  { id: 'payroll-report-departments', label: 'Department Cost' },
  { id: 'payroll-report-summary', label: 'YTD / FY Summary' },
  { id: 'payroll-report-payments', label: 'Payment Status' },
  { id: 'payroll-report-audit', label: 'Audit Trail' }
];

const COLS: Record<string, string[]> = {
  'employee-master': ['Employee ID', 'Name', 'Role', 'Department', 'Designation', 'Employment Type', 'Joining Date', 'Monthly Salary', 'Status', 'Reporting Manager'],
  'daily-attendance': ['Employee ID', 'Name', 'Date', 'Status'],
  'monthly-attendance': ['Employee ID', 'Name', 'Department', 'Present', 'Absent', 'Leave', 'Total'],
  'leave-balance': ['Employee ID', 'Name', 'Leave Type', 'Opening', 'Accrued', 'Used', 'Remaining'],
  'leave-utilisation': ['Employee ID', 'Name', 'Department', 'Leave Applications', 'Total Days'],
  'payroll-register': ['Employee ID', 'Name', 'Department', 'Run ID', 'Date', 'Amount', 'Method', 'Status'],
  'salary-expense': ['Employee ID', 'Name', 'Department', 'Designation', 'Monthly Salary', 'Total Paid'],
  'dept-salary': ['Department', 'Employee Count', 'Monthly Salary Bill', 'Total Paid (all time)'],
  'joining-report': ['Employee ID', 'Name', 'Joining Date', 'Department', 'Designation', 'Employment Type', 'Monthly Salary'],
  'exit-report': ['Employee ID', 'Name', 'Last Known Department', 'Last Known Designation', 'Status'],
  'payroll-report-register': ['Month', 'Employee', 'Department', 'Paid', 'Unpaid', 'Gross', 'Deductions', 'Net'],
  'payroll-report-departments': ['Department', 'Headcount', 'Months Paid', 'Gross', 'Deductions', 'Net Cost', 'Avg / Head'],
  'payroll-report-summary': ['Period', 'Months', 'Gross', 'Deductions', 'Net'],
  'payroll-report-payments': ['Month', 'Employee', 'Net Payable', 'Paid', 'Outstanding', 'Failed', 'Pending'],
  'payroll-report-audit': ['When', 'Who', 'Action', 'Resource', 'Summary']
};

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './reports.component.html',
  styleUrl: './reports.component.css'
})
export class ReportsComponent implements OnInit {
  readonly hrReports = HR_REPORTS;
  readonly payrollReports = PAYROLL_REPORTS;

  report = 'employee-master';
  cols: string[] = [];
  rows: any[] = [];
  summary: any = null;
  loading = false;
  error = '';

  from = '';
  to = '';
  search = '';
  payrollFrom = '';
  payrollTo = '';
  payrollMonth = '';
  year = new Date().getFullYear();
  auditFrom = '';
  auditTo = '';
  resource = '';
  months: string[] = [];

  private employees: any[] = [];
  private attendance: any[] = [];
  private leaveRequests: any[] = [];
  private leaveBalances: any[] = [];
  private leaveTypes: any[] = [];
  private salaryPayments: any[] = [];
  private employeeById = new Map<string, any>();
  private departmentNameById = new Map<string, string>();
  private designationNameById = new Map<string, string>();
  private leaveTypeNameById = new Map<string, string>();

  constructor(private hr: HrService, private svc: ReportsService) {
    const now = new Date();
    for (let i = 0; i < 24; i++) {
      const d = new Date(now.getFullYear(), now.getMonth() - i, 1);
      this.months.push(`${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`);
    }
    this.payrollTo = this.months[0];
    this.payrollFrom = this.months[Math.min(5, this.months.length - 1)];
    this.payrollMonth = this.payrollTo;
    this.auditFrom = this.iso(new Date(now.getFullYear(), now.getMonth(), 1));
    this.auditTo = this.iso(new Date(now.getFullYear(), now.getMonth() + 1, 0));
  }

  ngOnInit(): void {
    this.loading = true;
    forkJoin({
      employees: this.hr.employees().pipe(catchError(() => of([]))),
      attendance: this.hr.attendance().pipe(catchError(() => of([]))),
      leaveRequests: this.hr.leaveRequests().pipe(catchError(() => of([]))),
      leaveBalances: this.hr.leaveBalances(new Date().getFullYear()).pipe(catchError(() => of([]))),
      leaveTypes: this.hr.leaveTypes().pipe(catchError(() => of([]))),
      salaryPayments: this.hr.salaryPayments().pipe(catchError(() => of([]))),
      departments: this.hr.departments().pipe(catchError(() => of([]))),
      designations: this.hr.designations().pipe(catchError(() => of([])))
    }).subscribe(data => {
      this.employees = data.employees || [];
      this.attendance = data.attendance || [];
      this.leaveRequests = data.leaveRequests || [];
      this.leaveBalances = data.leaveBalances || [];
      this.leaveTypes = data.leaveTypes || [];
      this.salaryPayments = data.salaryPayments || [];
      this.buildMaps(data.departments || [], data.designations || []);
      this.refresh();
    });
  }

  get isPayroll(): boolean { return this.report.startsWith('payroll-report-'); }
  get title(): string { return [...HR_REPORTS, ...PAYROLL_REPORTS].find(r => r.id === this.report)?.label || this.report; }

  selectReport(id: string): void {
    this.report = id;
    this.rows = [];
    this.summary = null;
    this.cols = COLS[id] || [];
    this.refresh();
  }

  refresh(): void {
    if (this.isPayroll) this.loadPayroll();
    else { this.loading = false; this.applyHrReport(); }
  }

  exportCsv(): void {
    if (!this.rows.length) return;
    const esc = (v: any) => `"${String(v ?? '').replace(/"/g, '""')}"`;
    const csv = [this.cols, ...this.rows.map(r => this.cols.map(c => r[c]))]
      .map(row => row.map(esc).join(',')).join('\r\n');
    const blob = new Blob(['\uFEFF' + csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `report-${this.report}.csv`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  }

  private iso(d: Date): string {
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  private money(n: any): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2 }).format(Number(n) || 0);
  }

  private qty(n: any): string { return Number(n || 0).toLocaleString('en-IN'); }
  private day(v: any): string { return v ? String(v).slice(0, 10) : '—'; }

  private buildMaps(departments: any[], designations: any[]): void {
    for (const d of departments) this.departmentNameById.set(String(d.id).toLowerCase(), d.name);
    for (const d of designations) this.designationNameById.set(String(d.id).toLowerCase(), d.name);
    for (const t of this.leaveTypes) this.leaveTypeNameById.set(String(t.id).toLowerCase(), t.name);
    for (const e of this.employees) {
      this.employeeById.set(String(e.id).toLowerCase(), e);
    }
  }

  private keyFor(e: any): string { return e.legacyId || String(e.id || ''); }
  private dept(e: any): string {
    const name = e.department || (e.departmentId ? this.departmentNameById.get(String(e.departmentId).toLowerCase()) : '');
    return name || '—';
  }
  private desig(e: any): string {
    const name = e.designation || (e.designationId ? this.designationNameById.get(String(e.designationId).toLowerCase()) : '');
    return name || '—';
  }
  private inPeriod(date: string): boolean {
    if (!this.from && !this.to) return true;
    if (this.from && !this.to) return date >= this.from;
    if (!this.from && this.to) return date <= this.to;
    return date >= this.from && date <= this.to;
  }

  private applyHrReport(): void {
    this.cols = COLS[this.report] || [];
    const search = this.search.trim().toLowerCase();
    let rows: any[] = [];

    switch (this.report) {
      case 'employee-master': {
        const list = search
          ? this.employees.filter(e => [e.name, e.role, this.dept(e), this.desig(e)].some(v => String(v || '').toLowerCase().includes(search)))
          : this.employees;
        rows = list.map(e => ({
          'Employee ID': this.keyFor(e),
          'Name': e.name,
          'Role': e.role || '—',
          'Department': this.dept(e),
          'Designation': this.desig(e),
          'Employment Type': e.employmentType || '—',
          'Joining Date': this.day(e.doj),
          'Monthly Salary': this.money(e.monthlySalary),
          'Status': e.active !== false ? 'Active' : 'Inactive',
          'Reporting Manager': e.reportingManager || '—'
        }));
        break;
      }
      case 'daily-attendance': {
        for (const a of this.attendance) {
          const e = this.employeeById.get(String(a.employeeId).toLowerCase());
          if (!e || e.active === false) continue;
          const date = this.day(a.date);
          if (!this.inPeriod(date)) continue;
          rows.push({ 'Employee ID': this.keyFor(e), 'Name': e.name, 'Date': date, 'Status': a.status || 'Unmarked' });
        }
        rows.sort((a, b) => a['Date'].localeCompare(b['Date']));
        break;
      }
      case 'monthly-attendance': {
        const counts = new Map<string, { e: any; p: number; a: number; l: number }>();
        for (const rec of this.attendance) {
          const e = this.employeeById.get(String(rec.employeeId).toLowerCase());
          if (!e || e.active === false) continue;
          const c = counts.get(this.keyFor(e)) || { e, p: 0, a: 0, l: 0 };
          if (rec.status === 'P') c.p++;
          else if (rec.status === 'A') c.a++;
          else if (rec.status) c.l++;
          counts.set(this.keyFor(e), c);
        }
        rows = [...counts.values()].map(c => ({
          'Employee ID': this.keyFor(c.e),
          'Name': c.e.name,
          'Department': this.dept(c.e),
          'Present': this.qty(c.p),
          'Absent': this.qty(c.a),
          'Leave': this.qty(c.l),
          'Total': this.qty(c.p + c.a + c.l)
        }));
        break;
      }
      case 'leave-balance': {
        const year = new Date().getFullYear();
        for (const b of this.leaveBalances) {
          if (Number(b.year) !== year) continue;
          const e = this.employeeById.get(String(b.employeeId).toLowerCase());
          if (!e || e.active === false) continue;
          const remaining = (Number(b.openingBalance) || 0) + (Number(b.accrued) || 0) + (Number(b.carryForward) || 0) - (Number(b.used) || 0);
          rows.push({
            'Employee ID': this.keyFor(e),
            'Name': e.name,
            'Leave Type': this.leaveTypeNameById.get(String(b.leaveTypeId).toLowerCase()) || b.leaveTypeId || '—',
            'Opening': this.qty(b.openingBalance),
            'Accrued': this.qty(b.accrued),
            'Used': this.qty(b.used),
            'Remaining': this.qty(remaining)
          });
        }
        break;
      }
      case 'leave-utilisation': {
        const usage = new Map<string, { e: any; count: number; days: number }>();
        for (const lr of this.leaveRequests) {
          if (lr.status !== 'approved') continue;
          const e = this.employeeById.get(String(lr.employeeId).toLowerCase());
          if (!e) continue;
          const u = usage.get(this.keyFor(e)) || { e, count: 0, days: 0 };
          u.count++;
          const start = new Date(lr.fromDate || lr.startDate);
          const end = new Date(lr.toDate || lr.endDate);
          if (!isNaN(start.getTime()) && !isNaN(end.getTime())) u.days += Math.ceil((end.getTime() - start.getTime()) / 86400000) + 1;
          usage.set(this.keyFor(e), u);
        }
        rows = [...usage.values()].map(u => ({
          'Employee ID': this.keyFor(u.e),
          'Name': u.e.name,
          'Department': this.dept(u.e),
          'Leave Applications': this.qty(u.count),
          'Total Days': this.qty(u.days)
        }));
        break;
      }
      case 'payroll-register': {
        rows = [...this.salaryPayments]
          .sort((a, b) => this.day(b.date).localeCompare(this.day(a.date)))
          .map(p => {
            const e = this.employeeById.get(String(p.employeeId).toLowerCase());
            return {
              'Employee ID': e ? this.keyFor(e) : String(p.employeeId || ''),
              'Name': e?.name || '—',
              'Department': e ? this.dept(e) : '—',
              'Run ID': p.payrollRunId || p.runId || '—',
              'Date': this.day(p.date),
              'Amount': this.money(p.amount),
              'Method': p.method || p.mode || '—',
              'Status': p.status || '—'
            };
          });
        break;
      }
      case 'salary-expense': {
        rows = this.employees.filter(e => e.active !== false).map(e => {
          const total = this.salaryPayments
            .filter(p => String(p.employeeId).toLowerCase() === String(e.id).toLowerCase())
            .reduce((sum, p) => sum + (Number(p.amount) || 0), 0);
          return {
            'Employee ID': this.keyFor(e),
            'Name': e.name,
            'Department': this.dept(e),
            'Designation': this.desig(e),
            'Monthly Salary': this.money(e.monthlySalary),
            'Total Paid': this.money(total)
          };
        }).sort((a, b) => b['Total Paid'].localeCompare(a['Total Paid']));
        break;
      }
      case 'dept-salary': {
        const groups = new Map<string, { count: number; salary: number }>();
        for (const e of this.employees.filter(e => e.active !== false)) {
          const key = e.department || this.departmentNameById.get(String(e.departmentId).toLowerCase()) || 'Unassigned';
          const g = groups.get(key) || { count: 0, salary: 0 };
          g.count++;
          g.salary += Number(e.monthlySalary) || 0;
          groups.set(key, g);
        }
        const paid = new Map<string, number>();
        for (const p of this.salaryPayments) {
          const e = this.employeeById.get(String(p.employeeId).toLowerCase());
          if (!e) continue;
          const key = e.department || this.departmentNameById.get(String(e.departmentId).toLowerCase()) || 'Unassigned';
          paid.set(key, (paid.get(key) || 0) + (Number(p.amount) || 0));
        }
        rows = [...groups.entries()].map(([department, g]) => ({
          'Department': department,
          'Employee Count': this.qty(g.count),
          'Monthly Salary Bill': this.money(g.salary),
          'Total Paid (all time)': this.money(paid.get(department) || 0)
        }));
        break;
      }
      case 'joining-report': {
        rows = this.employees.filter(e => e.doj && this.inPeriod(this.day(e.doj))).map(e => ({
          'Employee ID': this.keyFor(e),
          'Name': e.name,
          'Joining Date': this.day(e.doj),
          'Department': this.dept(e),
          'Designation': this.desig(e),
          'Employment Type': e.employmentType || '—',
          'Monthly Salary': this.money(e.monthlySalary)
        })).sort((a, b) => a['Joining Date'].localeCompare(b['Joining Date']));
        break;
      }
      case 'exit-report': {
        rows = this.employees.filter(e => e.active === false).map(e => ({
          'Employee ID': this.keyFor(e),
          'Name': e.name,
          'Last Known Department': this.dept(e),
          'Last Known Designation': this.desig(e),
          'Status': 'Inactive / Exited'
        }));
        break;
      }
    }
    this.rows = rows;
  }

  private loadPayroll(): void {
    this.loading = true;
    let request;
    switch (this.report) {
      case 'payroll-report-register': request = this.svc.payrollRegister(this.payrollFrom, this.payrollTo); break;
      case 'payroll-report-departments': request = this.svc.payrollDepartments(this.payrollFrom, this.payrollTo); break;
      case 'payroll-report-summary': request = this.svc.payrollSummary(this.year); break;
      case 'payroll-report-payments': request = this.svc.payrollPayments(this.payrollMonth); break;
      default: request = this.svc.payrollAudit(this.auditFrom, this.auditTo, this.resource); break;
    }
    request.subscribe({
      next: (data: any) => { this.applyPayroll(data); this.loading = false; },
      error: (e: any) => { this.rows = []; this.summary = null; this.loading = false; this.error = e?.error?.error || 'Could not load report.'; }
    });
  }

  private applyPayroll(data: any): void {
    this.cols = COLS[this.report] || [];
    const rows = data?.rows || [];
    switch (this.report) {
      case 'payroll-report-register':
        this.rows = rows.map((r: any) => ({
          'Month': r.month,
          'Employee': r.employeeName,
          'Department': r.department || '—',
          'Paid': r.paidDays,
          'Unpaid': r.unpaidDays,
          'Gross': this.money(r.grossEarnings),
          'Deductions': this.money(r.totalDeductions),
          'Net': this.money(r.netPayable)
        }));
        break;
      case 'payroll-report-departments':
        this.rows = rows.map((r: any) => ({
          'Department': r.department,
          'Headcount': r.headcount,
          'Months Paid': r.monthsPaid,
          'Gross': this.money(r.grossEarnings),
          'Deductions': this.money(r.totalDeductions),
          'Net Cost': this.money(r.netPayable),
          'Avg / Head': this.money(r.averagePerHead)
        }));
        break;
      case 'payroll-report-summary':
        this.summary = data;
        this.rows = [
          { 'Period': `Year to Date (${data.year})`, 'Months': data.ytd.months, 'Gross': this.money(data.ytd.grossEarnings), 'Deductions': this.money(data.ytd.totalDeductions), 'Net': this.money(data.ytd.netPayable) },
          { 'Period': `Financial Year (${data.financialYear})`, 'Months': data.financialYearTotal.months, 'Gross': this.money(data.financialYearTotal.grossEarnings), 'Deductions': this.money(data.financialYearTotal.totalDeductions), 'Net': this.money(data.financialYearTotal.netPayable) }
        ];
        break;
      case 'payroll-report-payments':
        this.rows = rows.map((r: any) => ({
          'Month': r.month,
          'Employee': r.employeeName,
          'Net Payable': this.money(r.netPayable),
          'Paid': this.money(r.paid),
          'Outstanding': this.money(r.outstanding),
          'Failed': r.failedCount,
          'Pending': r.pendingCount
        }));
        break;
      case 'payroll-report-audit':
        this.rows = (data?.entries || []).map((e: any) => ({
          'When': e.ts ? new Date(e.ts).toLocaleString('en-IN') : '—',
          'Who': e.createdBy || e.user || 'system',
          'Action': e.method,
          'Resource': e.resource,
          'Summary': e.summary
        }));
        break;
    }
  }
}
