import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AccountingService } from './accounting.service';
import { KpiCardComponent } from '../../shared/components/kpi-card/kpi-card.component';

type Tab = 'entries' | 'trial' | 'pl' | 'bs' | 'ledger';

function localIsoDate(d = new Date()): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-accounting',
  standalone: true,
  imports: [CommonModule, FormsModule, KpiCardComponent],
  templateUrl: './accounting.component.html'
})
export class AccountingComponent implements OnInit {
  tab: Tab = 'entries';
  message = '';
  error = '';

  entries: any[] = [];
  totalCount = 0;
  page = 1;
  pageSize = 50;
  refTypes = ['', 'manual', 'sale', 'purchase', 'receipt', 'expense', 'payment', 'opening', 'closing', 'reversal'];
  entryFilter = { refType: '', from: '', to: '' };
  expanded: any = null;

  showCreate = false;
  saving = false;
  busy = false;
  form: any = this.empty();
  showOpening = false;
  showInvoicePayment = false;
  opening: any = this.emptyOpening();
  invoicePayment: any = this.emptyInvoicePayment();

  trial: any = null;
  pl: any = null;
  bs: any = null;
  ledgerRows: any[] = [];
  ledgerAccount = '';
  accounts: any[] = [];
  from = '';
  to = '';

  constructor(private svc: AccountingService) {}

  ngOnInit(): void {
    this.loadEntries();
    this.loadTrial();
    this.loadKpis();
  }

  private loadKpis(): void {
    this.svc.profitLoss().subscribe({ next: r => this.pl = r, error: (e: any) => this.error = e?.error?.error || 'Could not load profit/loss.' });
    this.svc.balanceSheet().subscribe({ next: r => this.bs = r, error: (e: any) => this.error = e?.error?.error || 'Could not load balance sheet.' });
  }

  private money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  private assetAmount(code: string): number {
    const rows = this.bs?.assets?.current ?? [];
    return Number(rows.find((r: any) => r.code === code)?.amount ?? 0);
  }

  get incomeLabel(): string { return this.money(Number(this.pl?.totalIncome ?? 0)); }
  get expensesLabel(): string { return this.money(Number(this.pl?.totalExpenses ?? 0)); }
  get profitLabel(): string { return this.money(Number(this.pl?.netProfit ?? 0)); }
  get profitPositive(): boolean { return Number(this.pl?.netProfit ?? 0) >= 0; }
  get cashLabel(): string { return this.money(this.assetAmount('1110') + this.assetAmount('1120')); }
  get receivablesLabel(): string { return this.money(this.assetAmount('1130')); }
  get payablesLabel(): string {
    const rows = this.bs?.liabilities?.current ?? [];
    return this.money(Number(rows.find((r: any) => r.code === '2110')?.amount ?? 0));
  }

  setTab(tab: Tab): void {
    this.tab = tab;
    this.error = '';
    if (tab === 'entries') this.loadEntries();
    if (tab === 'trial') this.loadTrial();
    if (tab === 'pl') this.loadPl();
    if (tab === 'bs') this.loadBs();
    if (tab === 'ledger') this.loadLedger();
  }

  private empty(): any {
    return { date: localIsoDate(), ref: '', narration: '', lines: [this.emptyLine(), this.emptyLine()] };
  }
  private emptyLine(): any { return { account: '', debit: 0, credit: 0 }; }
  private emptyOpening(): any { return { date: localIsoDate(), lines: [this.emptyLine(), this.emptyLine()] }; }
  private emptyInvoicePayment(): any { return { billId: '', invoiceNumber: '', clientName: '', amount: 0, mode: 'cash', date: localIsoDate() }; }

  get openingDebit(): number { return (this.opening.lines ?? []).reduce((s: number, l: any) => s + Number(l.debit || 0), 0); }
  get openingCredit(): number { return (this.opening.lines ?? []).reduce((s: number, l: any) => s + Number(l.credit || 0), 0); }
  get openingBalanced(): boolean { return Math.abs(this.openingDebit - this.openingCredit) <= 0.02; }

  addOpeningLine(): void { this.opening.lines.push(this.emptyLine()); }
  removeOpeningLine(i: number): void { if (this.opening.lines.length <= 2) return; this.opening.lines.splice(i, 1); }

  postOpening(): void {
    if (this.busy) return;
    this.message=''; this.error='';
    const lines = (this.opening.lines ?? []).filter((l: any) => String(l.account ?? '').trim()).map((l: any) => ({ account: String(l.account).trim(), debit: Number(l.debit || 0), credit: Number(l.credit || 0) }));
    if (lines.length < 2) { this.error = 'Opening balance needs at least two account lines.'; return; }
    if (!this.openingBalanced) { this.error = `Opening balance is unbalanced: Dr ${this.openingDebit} vs Cr ${this.openingCredit}.`; return; }
    this.busy = true;
    this.svc.openingBalance({ date: this.opening.date, lines }).subscribe({
      next: () => { this.busy = false; this.showOpening=false; this.opening=this.emptyOpening(); this.message='Opening balance posted.'; this.loadEntries(); },
      error: (e: any) => { this.busy = false; this.error = e?.error?.error || 'Could not post opening balance.'; }
    });
  }

  postInvoicePayment(): void {
    if (this.busy) return;
    this.message=''; this.error='';
    if (!(Number(this.invoicePayment.amount) > 0)) { this.error='Amount must be greater than zero.'; return; }
    this.busy = true;
    this.svc.invoicePayment({
      billId: this.invoicePayment.billId || null, invoiceNumber: this.invoicePayment.invoiceNumber, clientName: this.invoicePayment.clientName,
      amount: Number(this.invoicePayment.amount), mode: this.invoicePayment.mode, date: this.invoicePayment.date
    }).subscribe({
      next: () => { this.busy = false; this.showInvoicePayment=false; this.invoicePayment=this.emptyInvoicePayment(); this.message='Invoice payment journal posted.'; this.loadEntries(); },
      error: (e: any) => { this.busy = false; this.error = e?.error?.error || 'Could not post invoice payment.'; }
    });
  }

  loadEntries(): void {
    this.svc.list(this.page, this.pageSize, this.entryFilter).subscribe({
      next: (r: any) => { this.entries = r?.items ?? []; this.totalCount = r?.totalCount ?? this.entries.length; },
      error: () => this.error = 'Could not load journal entries.'
    });
  }

  get totalPages(): number { return Math.max(1, Math.ceil(this.totalCount / this.pageSize)); }

  go(delta: number): void {
    const next = this.page + delta;
    if (next < 1 || next > this.totalPages) return;
    this.page = next;
    this.loadEntries();
  }

  toggle(entry: any): void {
    if (this.expanded?.id === entry.id) { this.expanded = null; return; }
    this.svc.get(entry.id).subscribe({
      next: (full: any) => this.expanded = full,
      error: () => this.error = 'Could not load journal lines.'
    });
  }

  get formDebit(): number { return (this.form.lines ?? []).reduce((s: number, l: any) => s + Number(l.debit || 0), 0); }
  get formCredit(): number { return (this.form.lines ?? []).reduce((s: number, l: any) => s + Number(l.credit || 0), 0); }
  get formBalanced(): boolean { return Math.abs(this.formDebit - this.formCredit) <= 0.02; }

  addLine(): void { this.form.lines.push(this.emptyLine()); }
  removeLine(i: number): void {
    if (this.form.lines.length <= 2) return;
    this.form.lines.splice(i, 1);
  }

  openCreate(): void {
    this.message = '';
    this.error = '';
    this.form = this.empty();
    this.showCreate = true;
  }

  create(): void {
    if (this.saving) return;
    this.message = '';
    this.error = '';
    const lines = (this.form.lines ?? [])
      .filter((l: any) => String(l.account ?? '').trim())
      .map((l: any) => ({ account: String(l.account).trim(), debit: Number(l.debit || 0), credit: Number(l.credit || 0) }));
    if (lines.length < 2) { this.error = 'A journal entry needs at least two account lines.'; return; }
    if (!this.formBalanced) { this.error = `Entry is unbalanced: Dr ${this.formDebit} vs Cr ${this.formCredit}.`; return; }
    if (this.formDebit === 0) { this.error = 'Entry has no amount.'; return; }
    this.saving = true;
    this.svc.create({ date: this.form.date, ref: this.form.ref, narration: this.form.narration, lines }).subscribe({
      next: () => {
        this.saving = false;
        this.showCreate = false;
        this.message = 'Journal entry posted.';
        this.loadEntries();
        this.trial = null;
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not post journal entry.'; }
    });
  }

  reverse(entry: any): void {
    if (this.busy) return;
    if (!confirm(`Reverse ${entry.ref || 'this entry'}? A new opposite entry will be posted.`)) return;
    this.message = '';
    this.error = '';
    this.busy = true;
    this.svc.reverse(entry.id, { date: localIsoDate(), narration: `Reversal of ${entry.ref || entry.id}` }).subscribe({
      next: () => { this.busy = false; this.message = 'Reversal posted.'; this.expanded = null; this.loadEntries(); },
      error: (e: any) => { this.busy = false; this.error = e?.error?.error || 'Could not reverse entry.'; }
    });
  }

  remove(entry: any): void {
    if (this.busy) return;
    if (!confirm(`Delete ${entry.ref || 'this journal entry'} and its lines? This cannot be undone.`)) return;
    this.message = '';
    this.error = '';
    this.busy = true;
    this.svc.remove(entry.id).subscribe({
      next: () => { this.busy = false; this.message = 'Journal entry deleted.'; this.expanded = null; this.loadEntries(); },
      error: (e: any) => { this.busy = false; this.error = e?.error?.error || 'Could not delete entry.'; }
    });
  }

  yearEndClose(): void {
    if (this.busy) return;
    if (!confirm('Post the year-end closing entry for today? Income and expense balances will be closed to retained earnings.')) return;
    this.message = '';
    this.error = '';
    this.busy = true;
    this.svc.yearEndClose(localIsoDate()).subscribe({
      next: (r: any) => { this.busy = false; this.message = r?.message || `Closing posted (${r?.count ?? 0} entries).`; this.loadEntries(); },
      error: (e: any) => { this.busy = false; this.error = e?.error?.error || 'Could not close the year.'; }
    });
  }

  loadTrial(): void {
    this.svc.trialBalance(this.from, this.to).subscribe({
      next: (r: any) => {
        this.trial = r;
        this.accounts = r?.rows ?? [];
      },
      error: () => this.error = 'Could not load trial balance.'
    });
  }

  loadPl(): void {
    this.svc.profitLoss(this.from, this.to).subscribe({
      next: (r: any) => this.pl = r,
      error: () => this.error = 'Could not load profit & loss.'
    });
  }

  loadBs(): void {
    this.svc.balanceSheet(this.from, this.to).subscribe({
      next: (r: any) => this.bs = r,
      error: () => this.error = 'Could not load balance sheet.'
    });
  }

  loadLedger(): void {
    if (!this.ledgerAccount.trim()) { this.ledgerRows = []; return; }
    this.svc.ledger(this.ledgerAccount.trim(), this.from, this.to).subscribe({
      next: (rows: any[]) => this.ledgerRows = rows ?? [],
      error: () => this.error = 'Could not load ledger.'
    });
  }

  applyRange(loader: () => void): void {
    this.error = '';
    loader();
  }

  accountLabel(a: any): string { return `${a.code} — ${a.name}`; }

  refClass(type: string): string {
    if (type === 'closing' || type === 'reversal') return 'warn';
    if (type === 'sale' || type === 'receipt') return 'ok';
    if (type === 'purchase' || type === 'expense') return 'bad';
    return 'info';
  }
}
