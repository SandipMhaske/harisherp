import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { OrdersService } from '../orders.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

function localIsoDate(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

const STATUSES = ['open', 'confirmed', 'converted', 'cancelled'];

@Component({
  selector: 'app-orders',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './orders.component.html'
})
export class OrdersComponent implements OnInit {
  rows: any[] = [];
  totalCount = 0;
  stats: any = null;
  page = 1;
  pageSize = 50;
  search = '';
  statusFilter = '';
  message = '';
  error = '';
  errors: { [key: string]: string } = {};
  loading = true;
  expandedId = '';
  readonly statuses = STATUSES;

  clients: any[] = [];
  products: any[] = [];

  showCreate = false;
  saving = false;
  form: any = this.empty();
  editing: any = null;

  constructor(private svc: OrdersService, private http: HttpClient) {}

  ngOnInit(): void {
    this.load();
    this.http.get<any>('/api/clients?page=1&pageSize=500').subscribe({ next: r => this.clients = r?.items ?? [], error: () => { this.error = 'Could not load clients.'; } });
    this.http.get<any>('/api/products?page=1&pageSize=500').subscribe({ next: r => this.products = r?.items ?? [], error: () => { this.error = 'Could not load products.'; } });
  }

  private empty(): any {
    return { orderNumber: '', clientId: '', clientName: '', orderDate: localIsoDate(), status: 'open', note: '', items: [this.emptyItem()] };
  }
  private emptyItem(): any { return { productId: '', productName: '', quantity: 1, rate: 0, taxPercent: 0 }; }

  clearFieldError(key: string): void { delete this.errors[key]; }

  load(): void {
    this.loading = true;
    this.svc.list(this.page, this.pageSize, this.statusFilter, this.search).subscribe({
      next: r => { this.rows = r?.items ?? []; this.totalCount = r?.totalCount ?? this.rows.length; this.loading = false; },
      error: (e: any) => { this.error = e?.error?.error || 'Could not load sales orders.'; this.loading = false; }
    });
    this.svc.summary().subscribe({ next: s => this.stats = s, error: () => { this.error = 'Could not load order summary.'; } });
  }

  applyFilters(): void {
    this.page = 1;
    this.load();
  }

  get pendingValueLabel(): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 })
      .format(Number(this.stats?.pendingValue || 0));
  }

  get filtered(): any[] { return this.rows; }

  get totalPages(): number { return Math.max(1, Math.ceil(this.totalCount / this.pageSize)); }

  go(delta: number): void {
    const next = this.page + delta;
    if (next < 1 || next > this.totalPages) return;
    this.page = next;
    this.load();
  }

  toggle(o: any): void { this.expandedId = this.expandedId === o.id ? '' : o.id; }

  pickClient(): void {
    const c = this.clients.find(x => x.id === this.form.clientId);
    if (c) this.form.clientName = c.name;
  }

  pickProduct(item: any): void {
    this.clearFieldError('item-' + this.form.items.indexOf(item) + '-productName');
    const p = this.products.find(x => x.id === item.productId);
    if (!p) return;
    item.productName = p.name;
    item.rate = p.rate ?? p.sellingPrice ?? 0;
    item.taxPercent = p.taxPercent ?? 0;
  }

  addItem(): void { this.form.items.push(this.emptyItem()); this.errors = {}; }
  removeItem(i: number): void {
    if (this.form.items.length === 1) this.form.items[0] = this.emptyItem();
    else this.form.items.splice(i, 1);
    this.errors = {};
  }

  lineTotal(i: any): number { return Number(i.quantity || 0) * Number(i.rate || 0); }
  get formTotal(): number { return (this.form.items ?? []).reduce((s: number, i: any) => s + this.lineTotal(i), 0); }

  openCreate(): void {
    this.message = '';
    this.error = '';
    this.form = this.empty();
    this.errors = {};
    this.showCreate = true;
  }

  create(): void {
    this.message = '';
    this.error = '';
    this.errors = {};
    const clientName = this.form.clientName.trim();
    if (!clientName) this.errors['clientName'] = 'Pick or enter a client.';
    if (!this.form.orderDate) this.errors['orderDate'] = 'Order date is required.';
    (this.form.items ?? []).forEach((i: any, idx: number) => {
      if (!String(i.productName ?? '').trim()) this.errors['item-' + idx + '-productName'] = 'Item name is required.';
      if (!(Number(i.quantity) > 0)) this.errors['item-' + idx + '-quantity'] = 'Qty must be greater than 0.';
      if (!(Number(i.rate) >= 0)) this.errors['item-' + idx + '-rate'] = 'Rate cannot be negative.';
      if (!(Number(i.taxPercent) >= 0 && Number(i.taxPercent) <= 100)) this.errors['item-' + idx + '-taxPercent'] = 'Tax % must be between 0 and 100.';
    });
    if (Object.keys(this.errors).length) { this.error = 'Fix the highlighted fields before saving.'; return; }
    const items = (this.form.items ?? []).map((i: any) => ({ productId: i.productId || null, productName: String(i.productName).trim(), quantity: Number(i.quantity), rate: Number(i.rate), taxPercent: Number(i.taxPercent) }));
    this.saving = true;
    this.svc.create({
      orderNumber: this.form.orderNumber || null,
      clientId: this.form.clientId || null,
      clientName,
      orderDate: this.form.orderDate,
      status: this.form.status,
      note: this.form.note,
      items
    }).subscribe({
      next: () => {
        this.saving = false;
        this.showCreate = false;
        this.form = this.empty();
        this.message = 'Sales order created.';
        this.load();
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not create order.'; }
    });
  }

  startEdit(o: any): void {
    this.message = '';
    this.error = '';
    this.editing = { ...o };
  }

  saveEdit(): void {
    if (!this.editing) return;
    this.svc.update(this.editing.id, { status: this.editing.status, note: this.editing.note }).subscribe({
      next: () => { this.editing = null; this.message = 'Order updated.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update order.'
    });
  }

  setStatus(o: any, status: string): void {
    this.message = '';
    this.error = '';
    this.svc.update(o.id, { status }).subscribe({
      next: () => { this.message = `Order marked ${status}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update order.'
    });
  }

  remove(o: any): void {
    if (!confirm(`Delete order ${o.orderNumber}?`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(o.id).subscribe({
      next: () => { this.message = 'Order deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete order.'
    });
  }

  convertToInvoice(o: any): void {
    this.message=''; this.error='';
    this.svc.convert(o.id).subscribe({
      next: r => { this.message = `Order converted to invoice ${r?.invoiceNumber ?? ''}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not convert order.'
    });
  }

  statusClass(status: string): string {
    if (status === 'converted') return 'ok';
    if (status === 'cancelled') return 'bad';
    if (status === 'confirmed') return 'info';
    return 'warn';
  }
}
