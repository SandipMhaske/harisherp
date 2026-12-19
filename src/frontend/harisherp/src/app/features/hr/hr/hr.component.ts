import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { HrService } from '../hr.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-hr',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './hr.component.html'
})
export class HrComponent implements OnInit {
  tab: 'employees' | 'attendance' | 'leave' = 'employees';
  employees: any[] = [];
  departments: any[] = [];
  designations: any[] = [];
  leaveTypes: any[] = [];
  leaveRequests: any[] = [];
  attendanceRows: any[] = [];
  message = '';
  error = '';

  empForm: any = this.emptyEmployee();
  attDate = today();
  attEmployee = '';
  attStatus = 'P';
  leaveForm: any = this.emptyLeave();

  constructor(private svc: HrService) {}

  ngOnInit(): void { this.load(); }

  get activeEmployees(): number { return this.employees.filter(e => e.active !== false).length; }
  get presentToday(): number { return this.attendanceRows.filter(r => r.status === 'P').length; }
  get absentToday(): number { return this.attendanceRows.filter(r => r.status === 'A').length; }
  get pendingLeave(): number { return this.leaveRequests.filter(r => r.status === 'pending').length; }

  load(): void {
    this.error = '';
    forkJoin({
      employees: this.svc.employees().pipe(catchError(() => { this.error = 'Could not load some HR data.'; return of([]); })),
      departments: this.svc.departments().pipe(catchError(() => { this.error = 'Could not load some HR data.'; return of([]); })),
      designations: this.svc.designations().pipe(catchError(() => { this.error = 'Could not load some HR data.'; return of([]); })),
      leaveTypes: this.svc.leaveTypes().pipe(catchError(() => { this.error = 'Could not load some HR data.'; return of([]); })),
      leaveRequests: this.svc.leaveRequests().pipe(catchError(() => { this.error = 'Could not load some HR data.'; return of([]); }))
    }).subscribe(d => {
      this.employees = d.employees;
      this.departments = d.departments;
      this.designations = d.designations;
      this.leaveTypes = d.leaveTypes;
      this.leaveRequests = d.leaveRequests;
      this.loadAttendance();
    });
  }

  private emptyEmployee(): any {
    return { name: '', phone: '', role: '', monthlySalary: 0, doj: today(), departmentId: '', designationId: '', active: true };
  }

  private emptyLeave(): any {
    return { employeeId: '', leaveTypeId: '', fromDate: today(), toDate: today(), reason: '' };
  }

  departmentName(id: string): string { return this.departments.find(d => d.id === id)?.name || '—'; }
  designationName(id: string): string { return this.designations.find(d => d.id === id)?.name || '—'; }
  employeeName(id: string): string { return this.employees.find(e => e.id === id)?.name || '—'; }
  leaveTypeName(id: string): string { return this.leaveTypes.find(t => t.id === id)?.name || '—'; }

  addEmployee(): void {
    this.flash();
    if (!this.empForm.name.trim()) { this.error = 'Employee name is required.'; return; }
    const body = { ...this.empForm, departmentId: this.empForm.departmentId || null, designationId: this.empForm.designationId || null };
    this.svc.createEmployee(body).subscribe({
      next: () => { this.empForm = this.emptyEmployee(); this.message = 'Employee added.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not add employee.'
    });
  }

  removeEmployee(row: any): void {
    if (!confirm(`Delete ${row.name}?`)) return;
    this.svc.deleteEmployee(row.id).subscribe({
      next: () => { this.message = 'Employee deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete employee.'
    });
  }

  loadAttendance(): void {
    this.svc.attendance(undefined, this.attDate, this.attDate).subscribe({
      next: rows => this.attendanceRows = rows,
      error: (e: any) => { this.attendanceRows = []; this.error = e?.error?.error || 'Could not load attendance.'; }
    });
  }

  markAttendance(): void {
    this.flash();
    if (!this.attEmployee) { this.error = 'Choose an employee.'; return; }
    this.svc.markAttendance({ employeeId: this.attEmployee, date: this.attDate, status: this.attStatus }).subscribe({
      next: () => { this.message = 'Attendance saved.'; this.loadAttendance(); },
      error: e => this.error = e?.error?.error || 'Could not save attendance.'
    });
  }

  addLeave(): void {
    this.flash();
    if (!this.leaveForm.employeeId || !this.leaveForm.leaveTypeId) { this.error = 'Choose an employee and leave type.'; return; }
    this.svc.createLeaveRequest({ ...this.leaveForm, status: 'pending' }).subscribe({
      next: () => { this.leaveForm = this.emptyLeave(); this.message = 'Leave request created.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not create leave request.'
    });
  }

  setLeaveStatus(row: any, status: string): void {
    this.flash();
    this.svc.updateLeaveRequest(row.id, { status, reason: row.reason }).subscribe({
      next: () => { this.message = `Leave ${status}.`; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update leave request.'
    });
  }

  removeLeave(row: any): void {
    if (!confirm('Delete this leave request?')) return;
    this.svc.deleteLeaveRequest(row.id).subscribe({
      next: () => { this.message = 'Leave request deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete leave request.'
    });
  }

  setTab(tab: 'employees' | 'attendance' | 'leave'): void {
    this.tab = tab;
    if (tab === 'attendance') this.loadAttendance();
  }

  private flash(): void { this.message = ''; this.error = ''; }
}
