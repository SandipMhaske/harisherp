import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HrService } from '../hr.service';

function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-attendance-locks',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './attendance-locks.component.html'
})
export class AttendanceLocksComponent implements OnInit {
  locks: any[] = [];
  employees: any[] = [];
  message = '';
  error = '';
  mode: 'month' | 'range' = 'month';
  form: any = { month: today().slice(0, 7), fromDate: today(), toDate: today(), employeeId: '', reason: 'Payroll processing' };

  constructor(private svc: HrService) {}

  ngOnInit(): void { this.load(); }

  load(): void {
    this.svc.attendanceLocks().subscribe({ next: rows => this.locks = rows, error: () => this.error = 'Could not load attendance locks.' });
    this.svc.employees().subscribe({ next: rows => this.employees = rows, error: () => { this.error = 'Could not load employees.'; } });
  }

  employeeName(id: string | null): string { return id ? (this.employees.find(e => e.id === id)?.name || '—') : 'All employees'; }

  create(): void {
    this.message = ''; this.error = '';
    const reason = String(this.form.reason ?? '').trim();
    if (!reason) { this.error = 'Reason is required.'; return; }
    if (this.mode === 'month' && !this.form.month) { this.error = 'Select a month.'; return; }
    if (this.mode === 'range' && (!this.form.fromDate || !this.form.toDate)) { this.error = 'Select from and to dates.'; return; }
    if (this.mode === 'range' && this.form.fromDate > this.form.toDate) { this.error = 'From date cannot be after to date.'; return; }
    const body: any = { employeeId: this.form.employeeId || null, reason };
    if (this.mode === 'month') body.month = this.form.month;
    else { body.fromDate = this.form.fromDate; body.toDate = this.form.toDate; }
    this.svc.createAttendanceLock(body).subscribe({
      next: () => { this.message = 'Attendance period locked.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not lock attendance period.'
    });
  }

  remove(row: any): void {
    if (!confirm('Unlock this attendance period?')) return;
    this.svc.deleteAttendanceLock(row.id).subscribe({
      next: () => { this.message = 'Attendance period unlocked.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not unlock attendance period.'
    });
  }
}
