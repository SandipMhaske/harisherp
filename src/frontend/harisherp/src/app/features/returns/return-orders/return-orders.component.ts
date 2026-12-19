import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';
import { ReturnOrdersService } from '../return-orders.service';

function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-return-orders',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './return-orders.component.html'
})
export class ReturnOrdersComponent implements OnInit {
  rows: any[] = [];
  clients: any[] = [];
  products: any[] = [];
  invoices: any[] = [];
  message = '';
  error = '';
  errors: { [key: string]: string } = {};
  loading = true;
  editingId: string | null = null;
  saving = false;
  form: any = this.empty();
  expandedId = '';

  constructor(private svc: ReturnOrdersService, private http: HttpClient) {}

  ngOnInit(): void { this.load(); }

  private empty(): any {
    return { returnNumber: '', invoiceId: '', invoiceNumber: '', clientId: '', clientName: '', returnDate: today(), reason: '', items: [this.emptyItem()] };
  }

  private emptyItem(): any { return { productId: '', productName: '', quantity: 1, rate: 0, taxPercent: 0 }; }

  clearFieldError(key: string): void { delete this.errors[key]; }

  load(): void {
    this.loading = true;
    this.svc.list(1, 200).subscribe({ next: r => { this.rows = r?.items || []; this.loading = false; }, error: (e: any) => { this.error = e?.error?.error || 'Could not load return orders.'; this.loading = false; } });
    this.http.get<any>('/api/clients?page=1&pageSize=500').subscribe({ next: r => this.clients = r?.items || [], error: () => { this.error = 'Could not load clients.'; } });
    this.http.get<any>('/api/products?page=1&pageSize=500').subscribe({ next: r => this.products = r?.items || [], error: () => { this.error = 'Could not load products.'; } });
    this.http.get<any>('/api/bills?page=1&pageSize=500').subscribe({ next: r => this.invoices = r?.items || [], error: () => { this.error = 'Could not load invoices.'; } });
  }

  pickInvoice(): void {
    this.clearFieldError('invoiceId');
    const invoice = this.invoices.find(x => x.id === this.form.invoiceId);
    if (!invoice) return;
    this.form.invoiceNumber = invoice.invoiceNumber || '';
    this.form.clientId = invoice.clientId || '';
    this.form.clientName = invoice.clientName || invoice.clientNameSnapshot || this.form.clientName;
  }

  invoiceLabel(invoice: any): string {
    const number = invoice.invoiceNumber || invoice.id;
    const client = invoice.clientName || invoice.clientNameSnapshot || '';
    const total = Number(invoice.total ?? invoice.netReceivable ?? 0);
    return [number, client, total ? total.toFixed(2) : ''].filter(Boolean).join(' · ');
  }

  subtotal(): number {
    return this.form.items.reduce((sum: number, i: any) => sum + Number(i.quantity || 0) * Number(i.rate || 0), 0);
  }

  get returnTotal(): number { return this.rows.reduce((sum, r) => sum + Number(r.total || 0), 0); }
  get linkedInvoiceCount(): number { return this.rows.filter(r => !!r.invoiceId || !!r.invoiceNumber).length; }
  get clientCount(): number { return new Set(this.rows.map(r => r.clientId || r.clientName).filter(Boolean)).size; }
  formatMoney(value: number): string { return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' }).format(Number(value || 0)); }

  addItem(): void { this.form.items.push(this.emptyItem()); this.errors = {}; }
  removeItem(index: number): void {
    if (this.form.items.length === 1) this.form.items[0] = this.emptyItem();
    else this.form.items.splice(index, 1);
    this.errors = {};
  }

  pickProduct(item: any): void {
    this.clearFieldError('item-' + this.form.items.indexOf(item) + '-productName');
    const p = this.products.find(x => x.id === item.productId);
    if (!p) return;
    item.productName = p.name;
    item.rate = p.sellingPrice || p.rate || 0;
    item.taxPercent = p.taxPercent || 0;
  }

  pickClient(): void {
    this.clearFieldError('clientName');
    const c = this.clients.find(x => x.id === this.form.clientId);
    this.form.clientName = c?.name || '';
  }

  save(): void {
    if (this.saving) return;
    this.flash();
    const clientName = this.form.clientName.trim();
    if (!this.form.clientId && !clientName) this.errors['clientName'] = 'Choose or enter a client.';
    if (!this.form.returnDate) this.errors['returnDate'] = 'Return date is required.';
    this.form.items.forEach((i: any, idx: number) => {
      if (!String(i.productName ?? '').trim()) this.errors['item-' + idx + '-productName'] = 'Item name is required.';
      if (!(Number(i.quantity) > 0)) this.errors['item-' + idx + '-quantity'] = 'Qty must be greater than 0.';
      if (!(Number(i.rate) >= 0)) this.errors['item-' + idx + '-rate'] = 'Rate cannot be negative.';
      if (!(Number(i.taxPercent) >= 0 && Number(i.taxPercent) <= 100)) this.errors['item-' + idx + '-taxPercent'] = 'Tax % must be between 0 and 100.';
    });
    if (Object.keys(this.errors).length) { this.error = 'Fix the highlighted fields before saving.'; return; }
    const items = this.form.items.map((i: any) => ({ productId: i.productId || null, productName: String(i.productName).trim(), quantity: Number(i.quantity), rate: Number(i.rate), taxPercent: Number(i.taxPercent) }));
    const body = {
      returnNumber: this.form.returnNumber || null,
      invoiceId: this.form.invoiceId || null,
      invoiceNumber: this.form.invoiceNumber,
      clientId: this.form.clientId || null,
      clientName,
      returnDate: this.form.returnDate,
      reason: this.form.reason,
      items
    };
    const req = this.editingId ? this.svc.update(this.editingId, body) : this.svc.create(body);
    this.saving = true;
    req.subscribe({
      next: () => { this.saving = false; this.message = this.editingId ? 'Return order updated.' : 'Return order created.'; this.reset(); this.load(); },
      error: e => { this.saving = false; this.error = e?.error?.error || 'Could not save return order.'; }
    });
  }

  edit(row: any): void {
    this.flash();
    this.editingId = row.id;
    this.form = {
      returnNumber: row.returnNumber,
      invoiceId: row.invoiceId || '',
      invoiceNumber: row.invoiceNumber,
      clientId: row.clientId || '',
      clientName: row.clientName,
      returnDate: String(row.returnDate).slice(0, 10),
      reason: row.reason,
      items: (row.items || []).map((i: any) => ({
        productId: i.productId || '', productName: i.productName, quantity: i.quantity, rate: i.rate, taxPercent: i.taxPercent
      }))
    };
    if (!this.form.items.length) this.form.items = [this.emptyItem()];
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  remove(row: any): void {
    if (!confirm(`Delete return order ${row.returnNumber}?`)) return;
    this.svc.remove(row.id).subscribe({
      next: () => { this.message = 'Return order deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete return order.'
    });
  }

  reset(): void { this.editingId = null; this.form = this.empty(); this.errors = {}; }
  toggle(id: string): void { this.expandedId = this.expandedId === id ? '' : id; }
  clientName(row: any): string { return row.clientName || this.clients.find(c => c.id === row.clientId)?.name || '—'; }

  private flash(): void { this.message = ''; this.error = ''; this.errors = {}; }
}
