import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { DeliveryApiService } from '../delivery-api.service';

@Component({
  selector: 'app-deliveries', standalone: true, imports: [CommonModule, RouterLink],
  template: `
  <div class="page">
    <div class="page-head"><h1>Deliveries</h1><p>Assigned deliveries and status.</p></div>
    <div *ngIf="loading" class="msg">Loading deliveries...</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="actions" style="flex-wrap:wrap;margin-bottom:12px">
      <button class="btn sm" [class.primary]="filter==='open'" (click)="filter='open'">Open ({{count('open')}})</button>
      <button class="btn sm" [class.primary]="filter==='all'" (click)="filter='all'">All ({{rows.length}})</button>
      <button class="btn sm" [class.primary]="filter==='delivered'" (click)="filter='delivered'">Delivered ({{count('delivered')}})</button>
      <button class="btn sm" [class.primary]="filter==='failed'" (click)="filter='failed'">Failed ({{count('failed')}})</button>
    </div>
    <div class="card">
      <div class="list" *ngIf="filtered().length; else empty">
        <a class="row" *ngFor="let d of filtered()" [routerLink]="[d.id]" style="text-decoration:none;color:inherit">
          <div>
            <div class="row-title">{{d.clientName || d.invoiceNumber || 'Delivery'}} <span class="badge" style="margin-left:6px">{{d.invoiceNumber || '—'}}</span></div>
            <div class="row-sub">{{d.deliveryAddress || 'No address'}}<span *ngIf="d.totalAmount"> · ₹{{d.totalAmount | number:'1.0-2'}}</span></div>
          </div>
          <span class="badge" [class.ok]="d.status==='delivered'||d.status==='closed'" [class.warn]="['assigned','picked-up','out-for-delivery','arrived'].includes(d.status)" [class.bad]="d.status==='failed'||d.status==='returned'">{{d.status}}</span>
        </a>
      </div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading...' : 'No deliveries assigned.'}}</div></ng-template>
    </div>
  </div>`
})
export class DeliveriesComponent implements OnInit {
  rows: any[] = []; err = ''; loading = true; filter: 'open' | 'all' | 'delivered' | 'failed' = 'open';
  constructor(private api: DeliveryApiService) {}
  ngOnInit() { this.api.myDeliveries().subscribe({ next: r => { this.rows = r || []; this.loading = false; }, error: e => { this.err = e?.error?.error || e?.message || 'Failed to load.'; this.loading = false; } }); }
  count(kind: string) { return this.rows.filter((r:any) => kind === 'all' ? true : this.inGroup(r.status, kind)).length; }
  filtered() { return this.rows.filter((r:any) => this.filter === 'all' || this.inGroup(r.status, this.filter)); }
  private inGroup(status: string, kind: string) {
    const open = !['delivered','closed','cancelled','returned'].includes(status);
    if (kind === 'open') return open;
    if (kind === 'delivered') return status === 'delivered' || status === 'closed';
    if (kind === 'failed') return status === 'failed' || status === 'returned';
    return true;
  }
}

