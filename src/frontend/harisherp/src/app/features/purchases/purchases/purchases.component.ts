import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PurchasesService } from '../purchases.service';

function localIsoDate(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-purchases',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './purchases.component.html'
})
export class PurchasesComponent implements OnInit {
  data: any = null;
  selectedId: string | null = null;
  amount: number | null = null;
  mode = 'bank transfer';
  date = localIsoDate();
  message = '';
  error = '';
  errors: { [key: string]: string } = {};
  expandedId = '';
  showCreate = false;
  saving = false;
  loading = true;

  purchase: any = this.emptyPurchase();

  constructor(private svc: PurchasesService) {}
  ngOnInit(): void { this.load(); }

  private emptyPurchase(): any {
    return {
      date: localIsoDate(), supplierName: '', supplierAddress: '', supplierGstin: '', invoiceNumber: '',
      applyRoundOff: false, pricesIncludeTax: false, interstate: false, note: '',
      items: [this.emptyItem()]
    };
  }

  private emptyItem(): any { return { name: '', hsn: '', quantity: 1, rate: 0, taxPercent: 0, cessPercent: 0 }; }

  clearFieldError(key: string): void { delete this.errors[key]; }

  load(): void {
    this.loading = true;
    this.svc.list(1, 200).subscribe({
      next: d => { this.data = d; this.loading = false; },
      error: () => { this.error = 'Could not load purchases.'; this.loading = false; }
    });
  }

  get rows(): any[] { return this.data?.items ?? []; }
  get totalPages(): number { return Math.max(1, Math.ceil((this.data?.totalCount ?? 0) / (this.data?.pageSize || 50))); }

  purchaseTotal(p: any): number {
    return (p.items ?? []).reduce((sum: number, i: any) =>
      sum + Number(i.quantity || 0) * Number(i.rate || 0) * (1 + Number(i.taxPercent || 0) / 100), 0);
  }

  paymentBalance(p: any): number {
    return Math.max(0, Number(p.totalAmount || 0) - Number(p.paidAmount || 0));
  }

  select(id: string): void {
    this.selectedId = id;
    this.amount = null;
    this.message = '';
    this.error = '';
  }

  cancel(): void {
    this.selectedId = null;
    this.amount = null;
  }

  save(): void {
    if (this.saving) return;
    this.message = '';
    this.error = '';
    this.errors = {};
    const id = this.selectedId;
    const amount = this.amount;
    if (!id) { this.error = 'Select a purchase first.'; return; }
    if (amount === null || !(Number(amount) > 0)) { this.errors['amount'] = 'Enter an amount greater than 0.'; return; }
    this.saving = true;
    this.svc.addPayment(id, { amount, mode: this.mode, date: this.date }).subscribe({
      next: () => { this.saving = false; this.cancel(); this.message = 'Payment recorded'; this.load(); },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Failed'; }
    });
  }

  addItem(): void { this.purchase.items.push(this.emptyItem()); this.errors = {}; }
  removeItem(i: number): void {
    if (this.purchase.items.length === 1) this.purchase.items[0] = this.emptyItem();
    else this.purchase.items.splice(i, 1);
    this.errors = {};
  }

  createTotal(): number {
    return this.purchase.items.reduce((sum: number, i: any) =>
      sum + Number(i.quantity || 0) * Number(i.rate || 0) * (1 + Number(i.taxPercent || 0) / 100), 0);
  }

  create(): void {
    if (this.saving) return;
    this.message = '';
    this.error = '';
    this.errors = {};
    const supplierName = this.purchase.supplierName.trim();
    if (!supplierName) this.errors['supplierName'] = 'Supplier name is required.';
    this.purchase.items.forEach((i: any, idx: number) => {
      if (!i.name?.trim()) this.errors['item-' + idx + '-name'] = 'Item name is required.';
      if (!(Number(i.quantity) > 0)) this.errors['item-' + idx + '-quantity'] = 'Qty must be greater than 0.';
      if (!(Number(i.rate) >= 0)) this.errors['item-' + idx + '-rate'] = 'Rate cannot be negative.';
      if (!(Number(i.taxPercent) >= 0 && Number(i.taxPercent) <= 100)) this.errors['item-' + idx + '-taxPercent'] = 'Tax % must be between 0 and 100.';
      if (!(Number(i.cessPercent) >= 0 && Number(i.cessPercent) <= 100)) this.errors['item-' + idx + '-cessPercent'] = 'Cess % must be between 0 and 100.';
    });
    if (Object.keys(this.errors).length) { this.error = 'Fix the highlighted fields before saving.'; return; }
    const items = this.purchase.items.map((i: any) => ({ name: i.name.trim(), hsn: i.hsn, quantity: Number(i.quantity), rate: Number(i.rate), taxPercent: Number(i.taxPercent), cessPercent: Number(i.cessPercent) }));
    this.saving = true;
    const body = { ...this.purchase, supplierName, items };
    this.svc.create(body).subscribe({
      next: () => {
        this.saving = false;
        this.showCreate = false;
        this.purchase = this.emptyPurchase();
        this.message = 'Purchase recorded.';
        this.load();
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not save purchase.'; }
    });
  }

  toggle(id: string): void { this.expandedId = this.expandedId === id ? '' : id; }
}
