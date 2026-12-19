import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';
import { SfaDeviceService } from '../../core/sfa-device.service';

type CartLine = { productId: string; productName: string; quantity: number; rate: number; taxPercent: number; lineTotal: number };

@Component({
  selector: 'app-orders', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Orders</h1><p>Create a sales order for an assigned customer. Prices are server-authoritative on save.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>

    <div class="card">
      <div class="card-head"><h2>New order</h2></div>
      <div class="form-grid">
        <div class="field span2"><label>Customer *</label>
          <select [(ngModel)]="clientId"><option value="">Select assigned customer...</option><option *ngFor="let c of customers" [value]="c.id">{{c.name}}{{c.city ? ' — ' + c.city : ''}}</option></select>
        </div>
        <div class="field span2"><label>Note</label><input [(ngModel)]="note" placeholder="Optional note" /></div>
      </div>

      <div class="section-title">Add item</div>
      <div class="search">
        <select [(ngModel)]="selectedProductId" style="flex:1">
          <option value="">Select product...</option>
          <option *ngFor="let p of products" [value]="p.id">{{p.name}} · ₹{{p.rate}} · {{p.taxPercent}}% · stock {{p.stock}}</option>
        </select>
        <input type="number" min="1" step="1" [(ngModel)]="qty" style="width:90px" placeholder="Qty" />
        <button class="btn" (click)="addLine()" [disabled]="!selectedProductId || !(qty>0)">Add</button>
      </div>

      <div class="list" *ngIf="cart.length; else noCart">
        <div class="row" *ngFor="let l of cart; let i = index">
          <div style="flex:1">
            <div class="row-title">{{l.productName}}</div>
            <div class="row-sub">Qty {{l.quantity}} × ₹{{l.rate | number:'1.2-2'}} · Tax {{l.taxPercent}}%</div>
          </div>
          <div style="font-weight:700">₹{{l.lineTotal | number:'1.2-2'}}</div>
          <button class="btn sm" (click)="remove(i)">Remove</button>
        </div>
        <div class="row"><div class="row-title">Total (estimate)</div><div style="font-weight:800;font-size:18px">₹{{total() | number:'1.2-2'}}</div></div>
      </div>
      <ng-template #noCart><div class="empty">No items added.</div></ng-template>

      <div class="actions" style="margin-top:12px">
        <button class="btn primary" (click)="submit()" [disabled]="busy || !clientId || !cart.length">{{busy ? 'Saving...' : 'Place order'}}</button>
        <button class="btn" (click)="cart=[]" [disabled]="!cart.length || busy">Clear</button>
      </div>
      <p class="muted" style="margin:12px 0 0;font-size:12px">Server validates assignment, product, and stock. Offline orders are queued and validated on sync.</p>
    </div>

    <div class="card">
      <div class="card-head"><h2>Order history</h2><button class="btn sm" (click)="loadOrders()">Refresh</button></div>
      <div class="list" *ngIf="orders.length; else empty">
        <div class="row" *ngFor="let o of orders">
          <div>
            <div class="row-title">{{o.orderNumber || 'Order'}} · {{o.clientName || 'Customer'}}</div>
            <div class="row-sub">{{o.orderDate | date:'mediumDate'}} · <span class="badge" [class.info]="o.status==='open'" [class.ok]="o.status==='converted' || o.status==='confirmed'" [class.warn]="o.status==='draft'" [class.bad]="o.status==='cancelled'">{{o.status}}</span></div>
          </div>
          <div style="font-weight:700">₹{{o.total | number:'1.2-2'}}</div>
        </div>
      </div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading orders...' : 'No orders found for assigned customers.'}}</div></ng-template>
    </div>
  </div>`
})
export class OrdersComponent implements OnInit {
  customers: any[] = []; products: any[] = []; orders: any[] = []; cart: CartLine[] = [];
  clientId = ''; note = ''; selectedProductId = ''; qty = 1;
  msg=''; err=''; busy=false; loading=true;
  constructor(private api: SfaService, private sync: SfaSyncService, private device: SfaDeviceService) {}
  ngOnInit() { this.load(); }
  load() {
    this.api.myCustomers().subscribe({ next: (r: any) => this.customers = r || [], error: (e: any) => { this.err = m(e) || 'Could not load customers.'; } });
    this.api.myProducts().subscribe({ next: (r: any) => this.products = r || [], error: (e: any) => { this.err = m(e) || 'Could not load products.'; } });
    this.loadOrders();
  }
  loadOrders() { this.loading = true; this.api.myOrders().subscribe({ next: (r: any) => { this.orders = r || []; this.loading = false; }, error: (e: any) => { this.err = m(e); this.loading = false; } }); }
  addLine() {
    const p = this.products.find(x => x.id === this.selectedProductId);
    if (!p || !(this.qty > 0)) return;
    const existing = this.cart.find(x => x.productId === p.id);
    if (existing) { existing.quantity = Number(existing.quantity) + Number(this.qty); existing.lineTotal = round2(existing.quantity * existing.rate); }
    else this.cart.push({ productId: p.id, productName: p.name, quantity: Number(this.qty), rate: Number(p.rate || 0), taxPercent: Number(p.taxPercent || 0), lineTotal: round2(Number(this.qty) * Number(p.rate || 0) * (1 + Number(p.taxPercent||0)/100)) });
    this.selectedProductId = ''; this.qty = 1;
  }
  remove(i: number) { this.cart.splice(i, 1); }
  total() { return round2(this.cart.reduce((s, l) => s + l.lineTotal, 0)); }
  submit() {
    this.err=''; this.msg='';
    if (!this.clientId) { this.err='Select a customer.'; return; }
    if (!this.cart.length) { this.err='Add at least one item.'; return; }
    const body = { clientId: this.clientId, note: this.note || '', items: this.cart.map(l => ({ productId: l.productId, productName: l.productName, quantity: l.quantity, rate: l.rate, taxPercent: l.taxPercent })) };
    if (!navigator.onLine) {
      const key = (crypto.randomUUID ? crypto.randomUUID() : 'ord-' + Date.now());
      this.sync.enqueue({ entityType: 'order', entityId: key, operationType: 'create', payload: body });
      this.msg = 'Offline: order queued. Sync from More when online (server will validate stock/assignment).';
      this.cart = []; this.note='';
      return;
    }
    this.busy = true;
    this.api.createOrder(body).subscribe({
      next: (r: any) => { this.msg = `Order saved (${r.orderNumber || r.id}).`; this.cart = []; this.note=''; this.busy=false; this.loadOrders(); },
      error: (e: any) => { this.err = m(e); this.busy=false; }
    });
  }
}
function round2(n: number) { return Math.round((n + Number.EPSILON) * 100) / 100; }
function m(e: any): string { return e?.error?.error || e?.error?.message || e?.message || 'Request failed.'; }
