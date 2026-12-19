import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HrService } from '../hr.service';

@Component({
  selector: 'app-leave-balances',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './leave-balances.component.html'
})
export class LeaveBalancesComponent implements OnInit {
  balances: any[] = [];
  employees: any[] = [];
  leaveTypes: any[] = [];
  year = new Date().getFullYear();
  message = '';
  error = '';
  form: any = this.empty();
  editing: any = null;

  constructor(private svc: HrService) {}

  ngOnInit(): void { this.load(); }

  private empty(): any {
    return { employeeId: '', leaveTypeId: '', year: new Date().getFullYear(), openingBalance: 0, accrued: 0, carryForward: 0, used: 0, adjusted: 0 };
  }

  load(): void {
    this.svc.leaveBalances().subscribe({ next: rows => this.balances = rows, error: () => this.error = 'Could not load leave balances.' });
    this.svc.employees().subscribe({ next: rows => this.employees = rows, error: () => { this.error = 'Could not load employees.'; } });
    this.svc.leaveTypes().subscribe({ next: rows => this.leaveTypes = rows, error: () => { this.error = 'Could not load leave types.'; } });
  }

  employeeName(id: string): string { return this.employees.find(e => e.id === id)?.name || '—'; }
  leaveTypeName(id: string): string { return this.leaveTypes.find(t => t.id === id)?.name || '—'; }
  balance(row: any): number {
    return Number(row.openingBalance || 0) + Number(row.accrued || 0) + Number(row.carryForward || 0) + Number(row.adjusted || 0) - Number(row.used || 0);
  }

  get rows(): any[] { return this.balances.filter(b => Number(b.year) === Number(this.year)); }

  create(): void {
    this.message = ''; this.error = '';
    if (!this.form.employeeId || !this.form.leaveTypeId) { this.error = 'Choose an employee and leave type.'; return; }
    const nums = [this.form.openingBalance, this.form.accrued, this.form.carryForward, this.form.used, this.form.adjusted].map((v: any) => Number(v));
    if (nums.some(v => v < 0 || Number.isNaN(v))) { this.error = 'Leave balance values cannot be negative.'; return; }
    const body = {
      ...this.form,
      openingBalance: nums[0], accrued: nums[1],
      carryForward: nums[2], used: nums[3], adjusted: nums[4]
    };
    body.balance = body.openingBalance + body.accrued + body.carryForward + body.adjusted - body.used;
    this.svc.createLeaveBalance(body).subscribe({
      next: () => { this.form = this.empty(); this.message = 'Leave balance created.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not create leave balance.'
    });
  }

  startEdit(row: any): void {
    this.message = ''; this.error = '';
    this.editing = { ...row };
  }

  saveEdit(): void {
    if (!this.editing) return;
    this.svc.updateLeaveBalance(this.editing.id, {
      openingBalance: Number(this.editing.openingBalance),
      accrued: Number(this.editing.accrued),
      carryForward: Number(this.editing.carryForward),
      used: Number(this.editing.used),
      adjusted: Number(this.editing.adjusted)
    }).subscribe({
      next: () => { this.editing = null; this.message = 'Leave balance updated.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update leave balance.'
    });
  }

  remove(row: any): void {
    if (!confirm('Delete this leave balance?')) return;
    this.svc.deleteLeaveBalance(row.id).subscribe({
      next: () => { this.message = 'Leave balance deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete leave balance.'
    });
  }
}
