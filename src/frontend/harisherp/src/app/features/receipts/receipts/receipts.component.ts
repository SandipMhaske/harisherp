import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ReceiptsFacade } from '../receipts.facade';
import { BillOption, CreateReceiptRequest, PagedResult, ReceiptDto } from '../receipts.models';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

@Component({
  selector: 'app-receipts',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, KpiCardComponent],
  templateUrl: './receipts.component.html'
})
export class ReceiptsComponent implements OnInit {
  data: PagedResult<ReceiptDto> | null = null;
  bills: BillOption[] = [];
  message = '';
  error = '';
  submitted = false;
  saving = false;
  form: FormGroup;

  constructor(private facade: ReceiptsFacade, private fb: FormBuilder) {
    this.form = fb.nonNullable.group({
      date: [this.today(), Validators.required],
      invoiceId: [''],
      clientName: ['', Validators.required],
      amount: [0, [Validators.required, Validators.min(0.01)]],
      paymentMode: ['cash'],
      referenceNo: [''],
      note: ['']
    });
  }

  ngOnInit(): void {
    this.facade.receipts$.subscribe(result => this.data = result);
    this.reloadBills();
    this.facade.load();
  }

  get items(): ReceiptDto[] { return this.data?.items ?? []; }

  get totalCollected(): number { return this.items.reduce((s, r) => s + Number(r.amount ?? 0), 0); }

  get thisMonthCount(): number {
    const now = new Date();
    return this.items.filter(r => {
      const d = new Date(r.date);
      return d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth();
    }).length;
  }

  get thisMonthTotal(): number {
    const now = new Date();
    return this.items.reduce((s, r) => {
      const d = new Date(r.date);
      return d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() ? s + Number(r.amount ?? 0) : s;
    }, 0);
  }

  get cashTotal(): number { return this.items.filter(r => r.paymentMode === 'cash').reduce((s, r) => s + Number(r.amount ?? 0), 0); }
  get digitalTotal(): number { return this.totalCollected - this.cashTotal; }

  money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  showError(name: string): boolean {
    const c = this.form.controls[name];
    return c.invalid && (c.touched || this.submitted);
  }

  onInvoiceChange(): void {
    const bill = this.bills.find(b => b.id === this.form.controls['invoiceId'].value);
    if (!bill) return;
    this.form.patchValue({
      clientName: bill.clientName ?? '',
      amount: Math.max(0, (bill.total ?? 0) - (bill.paidAmount ?? 0))
    });
  }

  submit(): void {
    if (this.saving) return;
    this.submitted = true;
    this.message = '';
    this.error = '';
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.error = 'Fix the highlighted fields before saving.';
      return;
    }
    const value = this.form.getRawValue();
    const amount = Number(value['amount']);
    const clientName = String(value['clientName'] ?? '').trim();
    const date = String(value['date'] ?? '').trim();

    const payload: CreateReceiptRequest = {
      date,
      clientName,
      amount,
      paymentMode: String(value['paymentMode']),
      referenceNo: String(value['referenceNo'] ?? ''),
      note: String(value['note'] ?? '')
    };
    if (value['invoiceId']) payload.invoiceId = String(value['invoiceId']);

    this.saving = true;
    this.facade.create(payload).subscribe({
      next: () => {
        this.saving = false;
        this.message = 'Receipt saved';
        this.resetForm();
        this.reloadBills();
      },
      error: (e) => { this.saving = false; this.error = typeof e?.error === 'string' ? e.error : e?.error?.error || 'Failed'; }
    });
  }

  private reloadBills(): void {
    this.facade.bills().subscribe(bills => this.bills = bills);
  }

  private resetForm(): void {
    this.submitted = false;
    this.form.reset({
      date: this.today(),
      invoiceId: '',
      clientName: '',
      amount: 0,
      paymentMode: 'cash',
      referenceNo: '',
      note: ''
    });
  }

  private today(): string {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }
}
