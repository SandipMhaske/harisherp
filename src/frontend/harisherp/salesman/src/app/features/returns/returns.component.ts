import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';

@Component({
  selector: 'app-returns', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Returns</h1><p>Record a return request for an assigned customer.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="card">
      <div class="form-grid">
        <div class="field span2"><label>Customer *</label>
          <select [(ngModel)]="form.clientId"><option value="">Select assigned customer...</option><option *ngFor="let c of customers" [value]="c.id">{{c.name}}</option></select>
        </div>
        <div class="field"><label>Product name *</label><input [(ngModel)]="form.productName" placeholder="Product" /></div>
        <div class="field"><label>Quantity *</label><input type="number" min="1" [(ngModel)]="form.quantity" /></div>
        <div class="field"><label>Rate</label><input type="number" min="0" [(ngModel)]="form.rate" /></div>
        <div class="field"><label>Date</label><input type="date" [(ngModel)]="form.date" /></div>
        <div class="field span2"><label>Reason</label><textarea [(ngModel)]="form.reason" placeholder="Reason for return"></textarea></div>
      </div>
      <div class="actions"><button class="btn primary" (click)="save()" [disabled]="busy || !form.clientId || !form.productName">{{busy?'Saving...':'Submit return'}}</button></div>
      <p class="muted" style="margin:12px 0 0;font-size:12px">Offline: return is queued and synced later.</p>
    </div>
    <div class="card"><div class="card-head"><h2>My returns</h2><button class="btn sm" (click)="load()">Refresh</button></div>
      <div class="list" *ngIf="rows.length; else empty"><div class="row" *ngFor="let r of rows"><div><div class="row-title">{{r.returnNumber}} · {{r.clientNameSnapshot}}</div><div class="row-sub">{{r.returnDate | date:'mediumDate'}} · ₹{{r.total | number:'1.2-2'}} · {{r.reason}}</div></div></div></div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading returns...' : 'No returns found.'}}</div></ng-template>
    </div>
  </div>`
})
export class ReturnsComponent implements OnInit {
  rows: any[] = []; customers: any[] = []; msg=''; err=''; busy=false; loading=true;
  form: any = { clientId:'', productName:'', quantity:1, rate:0, date:new Date().toISOString().slice(0,10), reason:'' };
  constructor(private api: SfaService, private sync: SfaSyncService) {}
  ngOnInit() { this.load(); this.api.myCustomers().subscribe({ next: (r: any) => this.customers = r || [], error: (e: any) => { this.err = e?.error?.error || e?.message || 'Failed to load customers.'; } }); }
  load() { this.loading = true; this.api.myReturns().subscribe({ next: (r: any) => { this.rows = r || []; this.loading = false; }, error: (e:any) => { this.err = e?.error?.error || e?.message || 'Failed to load returns.'; this.loading = false; } }); }
  save() {
    this.err=''; this.msg=''; if (!this.form.clientId || !this.form.productName) { this.err='Customer and product required.'; return; }
    const c = this.customers.find(x => x.id === this.form.clientId);
    const body = { clientId: this.form.clientId, clientName: c?.name || '', returnDate: this.form.date ? new Date(this.form.date).toISOString() : null, reason: this.form.reason || '', items: [{ productName: this.form.productName, quantity: Number(this.form.quantity||0), rate: Number(this.form.rate||0), taxPercent: 0 }] };
    if (!navigator.onLine) { this.sync.enqueue({ entityType: 'return', entityId: 'ret-' + Date.now(), operationType: 'create', payload: body }); this.msg='Offline: return queued for sync.'; this.form.productName=''; this.form.reason=''; return; }
    this.busy=true;
    this.api.createReturn(body).subscribe({ next: () => { this.msg='Return submitted.'; this.form.productName=''; this.form.reason=''; this.busy=false; this.load(); }, error: (e: any) => { if (!navigator.onLine || e?.status === 0) { this.sync.enqueue({ entityType: 'return', entityId: 'ret-' + Date.now(), operationType: 'create', payload: body }); this.msg='Offline: return queued for sync.'; this.busy=false; } else { this.err=e?.error?.error || e?.message || 'Failed.'; this.busy=false; } } });
  }
}
