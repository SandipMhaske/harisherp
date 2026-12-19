import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { HrService } from '../../hr/hr.service';
import { PayrollService } from '../payroll.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-payroll',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './payroll.component.html'
})
export class PayrollComponent implements OnInit {
  tab: 'periods' | 'runs' | 'payslips' | 'payments' | 'settlements' = 'periods';
  periods: any[] = [];
  runs: any[] = [];
  payslips: any[] = [];
  payments: any[] = [];
  settlements: any[] = [];
  employees: any[] = [];
  message = '';
  error = '';
  errors: { [key: string]: string } = {};

  periodForm: any = this.emptyPeriod();
  runForm: any = { payrollPeriodId: '', status: 'draft' };
  payslipRunId = '';
  paymentForm: any = this.emptyPayment();
  settlementForm: any = this.emptySettlement();
  editingSettlement: any = null;

  constructor(private payroll: PayrollService, private hr: HrService) {}

  ngOnInit(): void { this.load(); }

  private emptyPeriod(): any {
    const d = new Date();
    return { year: d.getFullYear(), month: d.getMonth() + 1, startDate: '', endDate: '', status: 'open' };
  }

  private emptyPayment(): any {
    return { employeeId: '', payrollRunId: '', amount: 0, date: today(), mode: 'Bank Transfer', method: 'Bank Transfer', referenceNo: '', status: 'pending', netPayable: 0 };
  }

  private emptySettlement(): any {
    return { employeeId: '', separationDate: today(), amount: 0, status: 'draft', note: '' };
  }

  load(): void {
    forkJoin({
      periods: this.payroll.periods().pipe(catchError(() => of([]))),
      runs: this.payroll.runs().pipe(catchError(() => of([]))),
      payslips: this.payroll.payslips().pipe(catchError(() => of([]))),
      payments: this.payroll.salaryPayments().pipe(catchError(() => of([]))),
      settlements: this.payroll.settlements().pipe(catchError(() => of([]))),
      employees: this.hr.employees().pipe(catchError(() => of([])))
    }).subscribe(d => {
      this.periods = d.periods;
      this.runs = d.runs;
      this.payslips = d.payslips;
      this.payments = d.payments;
      this.settlements = d.settlements;
      this.employees = d.employees;
    });
  }

  employeeName(id: string | null): string { return id ? (this.employees.find(e => e.id === id)?.name || '—') : '—'; }
  periodLabel(id: string): string {
    const p = this.periods.find(x => x.id === id);
    return p ? `${String(p.month).padStart(2, '0')}/${p.year}` : '—';
  }

  get visiblePayslips(): any[] {
    return this.payslipRunId ? this.payslips.filter(p => p.payrollRunId === this.payslipRunId) : this.payslips;
  }

  money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  get latestRun(): any {
    const rank = (r: any) => {
      const p = this.periods.find(x => x.id === r.payrollPeriodId);
      return p ? Number(p.year) * 12 + Number(p.month) : 0;
    };
    return [...this.runs].sort((a, b) => rank(b) - rank(a))[0] ?? null;
  }

  get pendingPayments(): any[] { return this.payments.filter(p => p.status !== 'paid' && p.status !== 'failed'); }
  get pendingPaymentsAmount(): number { return this.pendingPayments.reduce((s, p) => s + Number(p.amount ?? 0), 0); }
  get openSettlements(): number { return this.settlements.filter(s => s.status !== 'paid' && s.status !== 'settled').length; }
  get latestNetLabel(): string { return this.money(Number(this.latestRun?.totalNetPay ?? 0)); }

  flash(): void { this.message = ''; this.error = ''; this.errors = {}; }
  clearFieldError(key: string): void { delete this.errors[key]; }
  private invalid(): boolean {
    if (!Object.keys(this.errors).length) return false;
    this.error = 'Fix the highlighted fields before saving.';
    return true;
  }

  createPeriod(): void {
    this.flash();
    const year = Number(this.periodForm.year);
    const month = Number(this.periodForm.month);
    if (!(year >= 2000 && year <= 2100)) this.errors['year'] = 'Enter a valid year (2000-2100).';
    if (!(month >= 1 && month <= 12)) this.errors['month'] = 'Enter a valid month (1-12).';
    if (this.invalid()) return;
    this.payroll.createPeriod({ ...this.periodForm, year, month }).subscribe({
      next: () => { this.periodForm = this.emptyPeriod(); this.errors = {}; this.message = 'Payroll period created.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not create payroll period.'
    });
  }

  setPeriodStatus(p: any, status: string): void {
    this.flash();
    this.payroll.updatePeriod(p.id, { status }).subscribe({
      next: () => { this.message = `Payroll period ${status}.`; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update payroll period.'
    });
  }

  deletePeriod(p: any): void {
    if (!confirm(`Delete payroll period ${this.periodLabel(p.id)}?`)) return;
    this.payroll.deletePeriod(p.id).subscribe({
      next: () => { this.message = 'Payroll period deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete payroll period.'
    });
  }

  createRun(): void {
    this.flash();
    if (!this.runForm.payrollPeriodId) this.errors['payrollPeriodId'] = 'Choose a payroll period.';
    if (this.invalid()) return;
    this.payroll.createRun({ payrollPeriodId: this.runForm.payrollPeriodId, status: 'draft' }).subscribe({
      next: () => { this.message = 'Payroll run created.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not create payroll run.'
    });
  }

  submitRun(r: any): void { this.message=''; this.error=''; this.payroll.submitRun(r.id).subscribe({ next: () => { this.message = 'Run submitted.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not submit.' }); }
  approveRun(r: any): void { this.message = ''; this.error = ''; this.payroll.approveRun(r.id).subscribe({ next: () => { this.message = 'Run approved.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not approve.' }); }
  rejectRun(r: any): void { this.message=''; this.error=''; this.payroll.rejectRun(r.id).subscribe({ next: () => { this.message = 'Run moved back to draft.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not reject.' }); }

  finalizeRun(r: any): void {
    if (!confirm('Finalize this payroll run? Finalized runs cannot be deleted.')) return;
    this.flash();
    this.payroll.finalizeRun(r.id).subscribe({
      next: () => { this.message = 'Payroll run finalized.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not finalize payroll run.'
    });
  }

  deleteRun(r: any): void {
    if (!confirm('Delete this payroll run?')) return;
    this.payroll.deleteRun(r.id).subscribe({
      next: () => { this.message = 'Payroll run deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete payroll run.'
    });
  }

  generatePayslips(r: any): void {
    this.flash();
    this.payroll.generatePayslips(r.id).subscribe({
      next: (rows: any[]) => { this.message = `${rows.length} payslip(s) generated.`; this.payslipRunId = r.id; this.tab = 'payslips'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not generate payslips.'
    });
  }

  createPayment(): void {
    this.flash();
    const amount = Number(this.paymentForm.amount);
    const netPayable = Number(this.paymentForm.netPayable) || amount;
    if (!this.paymentForm.employeeId) this.errors['paymentEmployeeId'] = 'Choose an employee.';
    if (!(amount > 0)) this.errors['paymentAmount'] = 'Enter an amount greater than 0.';
    if (netPayable < 0) this.errors['paymentAmount'] = 'Net payable cannot be negative.';
    if (!this.paymentForm.date) this.errors['paymentDate'] = 'Payment date is required.';
    if (this.invalid()) return;
    this.payroll.createSalaryPayment({
      ...this.paymentForm,
      payrollRunId: this.paymentForm.payrollRunId || null,
      amount,
      netPayable
    }).subscribe({
      next: () => { this.paymentForm = this.emptyPayment(); this.errors = {}; this.message = 'Salary payment recorded.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not record salary payment.'
    });
  }

  setPaymentStatus(p: any, status: string): void {
    this.flash();
    this.payroll.updateSalaryPayment(p.id, status).subscribe({
      next: () => { this.message = `Payment marked ${status}.`; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update payment.'
    });
  }

  deletePayment(p: any): void {
    if (!confirm('Delete this salary payment?')) return;
    this.payroll.deleteSalaryPayment(p.id).subscribe({
      next: () => { this.message = 'Salary payment deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete salary payment.'
    });
  }

  createSettlement(): void {
    this.flash();
    const amount = Number(this.settlementForm.amount);
    if (!this.settlementForm.employeeId) this.errors['settlementEmployeeId'] = 'Choose an employee.';
    if (amount < 0 || Number.isNaN(amount)) this.errors['settlementAmount'] = 'Settlement amount cannot be negative.';
    if (!this.settlementForm.separationDate) this.errors['separationDate'] = 'Separation date is required.';
    if (this.invalid()) return;
    this.payroll.createSettlement({ ...this.settlementForm, amount }).subscribe({
      next: () => { this.settlementForm = this.emptySettlement(); this.errors = {}; this.message = 'Settlement created.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not create settlement.'
    });
  }

  startEditSettlement(s: any): void { this.flash(); this.editingSettlement = { ...s, separationDate: String(s.separationDate).slice(0, 10) }; }

  saveSettlement(): void {
    if (!this.editingSettlement) return;
    this.flash();
    const amount = Number(this.editingSettlement.amount);
    if (amount < 0 || Number.isNaN(amount)) this.errors['editAmount'] = 'Settlement amount cannot be negative.';
    if (this.invalid()) return;
    this.payroll.updateSettlement(this.editingSettlement.id, {
      status: this.editingSettlement.status,
      note: this.editingSettlement.note,
      amount
    }).subscribe({
      next: () => { this.editingSettlement = null; this.message = 'Settlement updated.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update settlement.'
    });
  }

  deleteSettlement(s: any): void {
    if (!confirm('Delete this settlement?')) return;
    this.payroll.deleteSettlement(s.id).subscribe({
      next: () => { this.message = 'Settlement deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete settlement.'
    });
  }
}
