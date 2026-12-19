import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { AttachmentsComponent } from '../../../core/attachments/attachments.component';
import { ExpensesService } from '../expenses.service';

function localIsoDate(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-expenses',
  standalone: true,
  imports: [CommonModule, FormsModule, AttachmentsComponent],
  templateUrl: './expenses.component.html'
})
export class ExpensesComponent implements OnInit {
  data: any = null;
  message = '';
  error = '';
  errors: { [key: string]: string } = {};
  search = '';
  showCreate = false;
  saving = false;
  loading = true;
  form: any = this.empty();

  constructor(private svc: ExpensesService) {}
  ngOnInit(): void { this.load(); }

  private empty(): any {
    return {
      date: localIsoDate(), description: '', category: 'General', amount: 0, gstAmount: 0, gstPercent: 0,
      vendorName: '', vendorGstin: '', invoiceNo: '', paymentMode: 'Cash', interstate: false, note: ''
    };
  }

  clearFieldError(key: string): void { delete this.errors[key]; }

  load(): void {
    this.loading = true;
    this.svc.list(1, 200).subscribe({
      next: d => { this.data = d; this.loading = false; },
      error: () => { this.error = 'Could not load expenses.'; this.loading = false; }
    });
  }

  get rows(): any[] {
    const items: any[] = this.data?.items ?? [];
    const q = this.search.trim().toLowerCase();
    if (!q) return items;
    return items.filter(e =>
      [e.description, e.category, e.vendorName, e.invoiceNo, e.paymentMode, e.date]
        .some(v => String(v ?? '').toLowerCase().includes(q)));
  }

  get total(): number {
    return (this.data?.items ?? []).reduce((sum: number, e: any) => sum + Number(e.amount || 0), 0);
  }

  create(): void {
    this.message = '';
    this.error = '';
    this.errors = {};
    const description = String(this.form.description ?? '').trim();
    const amount = Number(this.form.amount);
    const gstAmount = Number(this.form.gstAmount);
    if (!description) this.errors['description'] = 'Description is required.';
    if (!(amount > 0)) this.errors['amount'] = 'Amount must be greater than zero.';
    if (gstAmount < 0) this.errors['gstAmount'] = 'GST amount cannot be negative.';
    if (!(Number(this.form.gstPercent) >= 0 && Number(this.form.gstPercent) <= 100)) this.errors['gstPercent'] = 'GST % must be between 0 and 100.';
    if (Object.keys(this.errors).length) { this.error = 'Fix the highlighted fields before saving.'; return; }
    this.saving = true;
    this.svc.create({
      ...this.form,
      description,
      category: String(this.form.category ?? '').trim() || 'General',
      vendorName: String(this.form.vendorName ?? '').trim(),
      vendorGstin: String(this.form.vendorGstin ?? '').trim(),
      invoiceNo: String(this.form.invoiceNo ?? '').trim(),
      note: String(this.form.note ?? '').trim(),
      amount,
      gstAmount,
      gstPercent: Number(this.form.gstPercent)
    }).subscribe({
      next: () => {
        this.saving = false;
        this.showCreate = false;
        this.form = this.empty();
        this.message = 'Expense recorded.';
        this.load();
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not save expense.'; }
    });
  }

  remove(e: any): void {
    if (!confirm(`Delete expense "${e.description}"?`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(e.id).subscribe({
      next: () => { this.message = 'Expense deleted.'; this.load(); },
      error: (err: any) => this.error = err?.error?.error || 'Could not delete expense.'
    });
  }
}
