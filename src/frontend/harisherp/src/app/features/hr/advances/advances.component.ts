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
  selector: 'app-advances',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './advances.component.html'
})
export class AdvancesComponent implements OnInit {
  advances: any[] = [];
  employees: any[] = [];
  message = '';
  error = '';
  search = '';
  statusFilter = '';
  form: any = this.empty();
  editing: any = null;
  repaying: any = null;
  repayment: any = { amount: 0, date: today(), method: 'Bank Transfer', refNo: '', note: '' };
  saving = false;

  constructor(private svc: HrService) {}

  ngOnInit(): void { this.load(); }

  private empty(): any { return { employeeId: '', amount: 0, date: today(), status: 'pending' }; }

  load(): void {
    this.svc.advances().subscribe({ next: rows => this.advances = rows, error: () => this.error = 'Could not load advances.' });
    this.svc.employees().subscribe({ next: rows => this.employees = rows, error: () => { this.error = 'Could not load employees.'; } });
  }

  employeeName(id: string): string { return this.employees.find(e => e.id === id)?.name || '—'; }
  outstanding(a: any): number { return Math.max(0, Number(a.amount || 0) - Number(a.repaidAmount || 0)); }

  get rows(): any[] {
    const q = this.search.trim().toLowerCase();
    return this.advances.filter(a => {
      if (this.statusFilter && a.status !== this.statusFilter) return false;
      if (!q) return true;
      return [this.employeeName(a.employeeId), a.status, a.amount, a.date].some(v => String(v ?? '').toLowerCase().includes(q));
    });
  }

  create(): void {
    if (this.saving) return;
    this.flash();
    const amount = Number(this.form.amount);
    if (!this.form.employeeId) { this.error = 'Choose an employee.'; return; }
    if (!(amount > 0)) { this.error = 'Enter an amount greater than 0.'; return; }
    this.saving = true;
    this.svc.createAdvance({ ...this.form, amount }).subscribe({
      next: () => { this.saving = false; this.form = this.empty(); this.message = 'Advance created.'; this.load(); },
      error: e => { this.saving = false; this.error = e?.error?.error || 'Could not create advance.'; }
    });
  }

  startEdit(a: any): void {
    this.flash();
    this.editing = { ...a, date: String(a.date).slice(0, 10) };
  }

  saveEdit(): void {
    if (!this.editing || this.saving) return;
    const amount = Number(this.editing.amount);
    const repaid = Number(this.editing.repaidAmount);
    if (!(amount > 0)) { this.error = 'Enter an amount greater than 0.'; return; }
    if (!(repaid >= 0)) { this.error = 'Repaid amount cannot be negative.'; return; }
    if (repaid > amount) { this.error = 'Repaid amount cannot exceed the advance amount.'; return; }
    this.saving = true;
    this.svc.updateAdvance(this.editing.id, {
      amount, date: this.editing.date, status: this.editing.status, repaidAmount: repaid
    }).subscribe({
      next: () => { this.saving = false; this.editing = null; this.message = 'Advance updated.'; this.load(); },
      error: e => { this.saving = false; this.error = e?.error?.error || 'Could not update advance.'; }
    });
  }

  startRepay(a: any): void {
    this.flash();
    this.repaying = a;
    this.repayment = { amount: this.outstanding(a), date: today(), method: 'Bank Transfer', refNo: '', note: '' };
  }

  saveRepayment(): void {
    if (!this.repaying || this.saving) return;
    const amount = Number(this.repayment.amount);
    if (!(amount > 0)) { this.error = 'Repayment must be greater than zero.'; return; }
    if (amount > this.outstanding(this.repaying) + 0.005) { this.error = 'Repayment cannot exceed the outstanding balance.'; return; }
    this.saving = true;
    this.svc.repayAdvance(this.repaying.id, { ...this.repayment, amount }).subscribe({
      next: (r: any) => {
        this.saving = false;
        this.message = `Repayment recorded. Outstanding: ${r.outstanding}.`;
        this.repaying = null;
        this.load();
      },
      error: e => { this.saving = false; this.error = e?.error?.error || 'Could not record repayment.'; }
    });
  }

  remove(a: any): void {
    if (this.saving) return;
    if (!confirm(`Delete advance for ${this.employeeName(a.employeeId)}?`)) return;
    this.saving = true;
    this.svc.deleteAdvance(a.id).subscribe({
      next: () => { this.saving = false; this.message = 'Advance deleted.'; this.load(); },
      error: e => { this.saving = false; this.error = e?.error?.error || 'Could not delete advance.'; }
    });
  }

  statusClass(status: string): string {
    if (status === 'closed' || status === 'repaid') return 'ok';
    if (status === 'active' || status === 'approved') return 'info';
    return 'warn';
  }

  private flash(): void { this.message = ''; this.error = ''; }
}
