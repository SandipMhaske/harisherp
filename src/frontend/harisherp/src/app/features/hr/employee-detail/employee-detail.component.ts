import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { HrService } from '../hr.service';
import { PayrollService } from '../../payroll/payroll.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

function monthStart(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-01`;
}

function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-employee-detail',
  standalone: true,
  imports: [CommonModule, RouterLink, KpiCardComponent],
  templateUrl: './employee-detail.component.html'
})
export class EmployeeDetailComponent implements OnInit {
  employee: any = null;
  departments: any[] = [];
  designations: any[] = [];
  leaveTypes: any[] = [];
  attendance: any[] = [];
  leaves: any[] = [];
  balances: any[] = [];
  payslips: any[] = [];
  loading = true;
  error = '';
  message = '';

  constructor(private route: ActivatedRoute, private hr: HrService, private payroll: PayrollService) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) { this.error = 'Employee not found.'; this.loading = false; return; }
    forkJoin({
      employee: this.hr.employees().pipe(catchError(() => of([]))),
      departments: this.hr.departments().pipe(catchError(() => of([]))),
      designations: this.hr.designations().pipe(catchError(() => of([]))),
      leaveTypes: this.hr.leaveTypes().pipe(catchError(() => of([]))),
      attendance: this.hr.attendance(id, monthStart(), today()).pipe(catchError(() => of([]))),
      leaves: this.hr.leaveRequests().pipe(catchError(() => of([]))),
      balances: this.hr.leaveBalances(new Date().getFullYear()).pipe(catchError(() => of([]))),
      payslips: this.payroll.payslips().pipe(catchError(() => of([])))
    }).subscribe(({ employee, departments, designations, leaveTypes, attendance, leaves, balances, payslips }) => {
      this.employee = (employee as any[]).find((e: any) => e.id === id) ?? null;
      this.departments = departments;
      this.designations = designations;
      this.leaveTypes = leaveTypes;
      this.attendance = attendance;
      this.leaves = (leaves as any[]).filter((l: any) => l.employeeId === id);
      this.balances = (balances as any[]).filter((b: any) => b.employeeId === id);
      this.payslips = (payslips as any[]).filter((p: any) => p.employeeId === id);
      this.loading = false;
      if (!this.employee) this.error = 'Employee not found.';
    });
  }

  departmentName(id: string): string { return this.departments.find(d => d.id === id)?.name || '—'; }
  designationName(id: string): string { return this.designations.find(d => d.id === id)?.name || '—'; }
  leaveTypeName(id: string): string { return this.leaveTypes.find(t => t.id === id)?.name || '—'; }

  money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  get presentCount(): number { return this.attendance.filter(a => a.status === 'P').length; }
  get absentCount(): number { return this.attendance.filter(a => a.status === 'A').length; }
  get pendingLeaves(): number { return this.leaves.filter(l => l.status === 'pending').length; }
  get totalBalance(): number { return this.balances.reduce((s, b) => s + Number(b.balance ?? 0), 0); }
  get lastPayslip(): any { return this.payslips[0] ?? null; }

  setLeaveStatus(leave: any, status: string): void {
    this.message = '';
    this.hr.updateLeaveRequest(leave.id, { status, reason: leave.reason }).subscribe({
      next: () => { this.message = `Leave ${status}.`; leave.status = status; },
      error: (e: any) => this.error = e?.error?.error || 'Could not update leave request.'
    });
  }

  leaveDays(leave: any): number {
    const from = new Date(leave.fromDate).getTime();
    const to = new Date(leave.toDate).getTime();
    if (isNaN(from) || isNaN(to)) return 0;
    return Math.max(1, Math.round((to - from) / 86400000) + 1);
  }

  statusClass(status: string): string {
    if (status === 'approved' || status === 'P') return 'ok';
    if (status === 'rejected' || status === 'A') return 'bad';
    if (status === 'pending' || status === 'L') return 'warn';
    return 'info';
  }
}
