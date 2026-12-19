import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';
import { SfaDeviceService } from '../../core/sfa-device.service';

@Component({
  selector: 'app-collections', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Collections</h1><p>Record a payment from an assigned customer. Posts to ERP when online; can queue offline.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
<div *ngIf="err" class="msg error">{{err}}</div>

    <div class="card">
      <div class="card-head"><h2>New collection</h2></div>
      <div class="form-grid">
        <div class="field span2"><label>Customer *</label>
          <select [(ngModel)]="form.clientId" (change)="onCustomer()">
            <option value="">Select assigned customer...</option>
            <option *ngFor="let c of customers" [value]="c.id">{{c.name}}{{c.city ? ' — ' + c.city : ''}}</option>
          </select>
        </div>
        <div class="field span2" *ngIf="invoices.length"><label>Against invoice (optional)</label>
          <select [(ngModel)]="form.invoiceId">
            <option value="">On account / no specific invoice</option>
            <option *ngFor="let i of invoices" [value]="i.invoiceId">{{i.invoiceNumber}} · due ₹{{i.balance | number:'1.2-2'}}</option>
          </select>
        </div>
        <div class="field"><label>Amount *</label><input type="number" min="0" step="0.01" [(ngModel)]="form.amount" placeholder="0.00" /></div>
        <div class="field"><label>Payment mode</label>
          <select [(ngModel)]="form.paymentMode"><option value="cash">Cash</option><option value="upi">UPI</option><option value="bank">Bank</option><option value="cheque">Cheque</option><option value="neft">NEFT</option><option value="rtgs">RTGS</option></select>
        </div>
        <div class="field"><label>Reference / UTR</label><input [(ngModel)]="form.referenceNo" placeholder="Optional" /></div>
        <div class="field"><label>Date</label><input type="date" [(ngModel)]="form.date" /></div>
        <div class="field span2"><label>Note</label><textarea [(ngModel)]="form.note" placeholder="Optional note"></textarea></div>
      </div>
      <div class="actions">
        <button class="btn primary" (click)="submit()" [disabled]="busy || !form.clientId || !(form.amount > 0)">{{busy ? 'Saving...' : 'Save collection'}}</button>
      </div>
      <p class="muted" style="margin:12px 0 0;font-size:12px">Online: posts immediately with server validation. Offline: queued and synced later (server still validates on sync).</p>
    </div>

    <div class="card" *ngIf="recent.length">
      <div class="card-head"><h2>Saved this session</h2></div>
      <div class="list">
        <div class="row" *ngFor="let r of recent">
          <div><div class="row-title">{{r.clientName}}</div><div class="row-sub">{{r.receiptNo || r.status || 'Receipt'}} · {{r.paymentMode}}<span *ngIf="r.referenceNo"> · {{r.referenceNo}}</span></div></div>
          <div style="font-weight:700">₹{{r.amount | number:'1.2-2'}}</div>
        </div>
      </div>
    </div>
  </div>`
})
export class CollectionsComponent implements OnInit {
  customers: any[] = []; invoices: any[] = []; recent: any[] = []; msg=''; err=''; busy=false;
  form: any = { clientId:'', invoiceId:'', amount: null, paymentMode:'cash', referenceNo:'', date: new Date().toISOString().slice(0,10), note:'' };
  constructor(private api: SfaService, private http: HttpClient, private sync: SfaSyncService, private device: SfaDeviceService) {}
  ngOnInit() { this.api.myCustomers().subscribe({ next: (r: any) => this.customers = r || [], error: (e: any) => { this.err = e?.error?.error || e?.message || 'Failed to load customers.'; } }); }
  onCustomer() {
    this.form.invoiceId = '';
    this.invoices = [];
    if (!this.form.clientId) return;
    this.api.myOutstanding().subscribe({ next: (rows: any[]) => this.invoices = (rows || []).filter(x => x.clientId === this.form.clientId), error: (e: any) => { this.invoices = []; this.err = e?.error?.error || e?.message || 'Failed to load outstanding invoices.'; } });
  }
  submit() {
    this.err=''; this.msg='';
    if (!this.form.clientId) { this.err='Select a customer.'; return; }
    if (!(Number(this.form.amount) > 0)) { this.err='Enter an amount greater than 0.'; return; }
    const c = this.customers.find(x => x.id === this.form.clientId);
    const key = (crypto.randomUUID ? crypto.randomUUID() : 'rcpt-' + Date.now() + '-' + Math.random().toString(36).slice(2));
    const body: any = {
      clientId: this.form.clientId,
      amount: Number(this.form.amount),
      paymentMode: this.form.paymentMode,
      referenceNo: this.form.referenceNo || '',
      note: this.form.note || '',
      date: this.form.date ? new Date(this.form.date).toISOString() : null,
      invoiceId: this.form.invoiceId || null
    };
    if (!navigator.onLine) {
      this.sync.enqueue({ entityType: 'collection', entityId: key, operationType: 'create', payload: body });
      this.recent.unshift({ clientName: c?.name || '', receiptNo: 'Queued', amount: body.amount, paymentMode: body.paymentMode, referenceNo: body.referenceNo, status: 'queued' });
      this.msg = 'Offline: collection queued. Sync from More when online.';
      this.form.amount = null; this.form.referenceNo=''; this.form.note=''; this.form.invoiceId='';
      return;
    }
    this.busy = true;
    this.http.post<any>('/api/v1/sfa/collections', body, { headers: new HttpHeaders({ 'Idempotency-Key': key }) }).subscribe({
      next: (r: any) => { this.recent.unshift(r); this.msg = `Collection saved (${r.receiptNo || 'receipt'}).`; this.form.amount = null; this.form.referenceNo=''; this.form.note=''; this.form.invoiceId=''; this.busy=false; this.onCustomer(); },
      error: (e: any) => { this.err = e?.error?.error || e?.message || 'Failed to save collection.'; this.busy=false; }
    });
  }
}
