import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { DeliveryApiService } from '../delivery-api.service';

@Component({
  selector: 'app-home', standalone: true, imports: [CommonModule, RouterLink],
  template: `
  <div class="page">
    <div class="page-head"><h1>Today's deliveries</h1><p>{{dash?.driverName ? ('Driver: ' + dash.driverName) : 'Track and complete assigned deliveries.'}}</p></div>
    <div *ngIf="dash && dash.linked===false" class="msg error">No delivery person linked to this login. Ask admin to link your Employee in ERP → Deliveries → Delivery person.</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="stats">
      <div class="stat"><div class="label">Assigned</div><div class="value">{{rows.length}}</div></div>
      <div class="stat"><div class="label">Pending</div><div class="value">{{pending()}}</div></div>
      <div class="stat"><div class="label">Delivered</div><div class="value">{{delivered()}}</div></div>
      <div class="stat"><div class="label">Failed</div><div class="value">{{failed()}}</div></div>
      <div class="stat"><div class="label">COD to collect</div><div class="value">₹{{codDue() | number:'1.0-2'}}</div></div>
    </div>
    <div class="card">
      <div class="card-head"><h2>Next deliveries</h2><a routerLink="/deliveries" class="btn sm">View all</a></div>
      <div class="list" *ngIf="rows.length; else empty">
        <a class="row" *ngFor="let d of rows.slice(0,8)" [routerLink]="['/deliveries', d.id]" style="text-decoration:none;color:inherit">
          <div>
            <div class="row-title">{{d.clientName || d.invoiceNumber || 'Delivery'}}</div>
            <div class="row-sub">{{d.deliveryAddress || 'No address'}}<span *ngIf="d.clientPhone"> · {{d.clientPhone}}</span></div>
          </div>
          <span class="badge" [class.ok]="d.status==='delivered'" [class.warn]="d.status==='out-for-delivery'||d.status==='assigned'||d.status==='picked-up'" [class.bad]="d.status==='failed'">{{d.status}}</span>
        </a>
      </div>
      <ng-template #empty><div class="empty">No deliveries found.</div></ng-template>
    </div>
  </div>`
})
export class HomeComponent implements OnInit {
  rows: any[] = []; dash: any = null; err = ''; loading = true;
  constructor(private api: DeliveryApiService) {}
  ngOnInit() {
    this.api.myDashboard().subscribe({ next: r => this.dash = r, error: () => { /* dashboard is optional; deliveries list shows main error */ } });
    this.api.myDeliveries().subscribe({ next: r => { this.rows = r || []; this.loading = false; }, error: e => { this.err = e?.error?.error || e?.message || 'Failed to load deliveries.'; this.loading = false; } });
  }
  pending() { return this.dash?.pending ?? this.rows.filter((r:any) => !['delivered','closed','cancelled','returned'].includes(r.status)).length; }
  delivered() { return this.dash?.delivered ?? this.rows.filter((r:any) => r.status === 'delivered' || r.status === 'closed').length; }
  failed() { return this.dash?.failed ?? this.rows.filter((r:any) => r.status === 'failed' || r.status === 'returned').length; }
  codDue() {
    return this.rows
      .filter((r:any) => !['delivered','closed','cancelled','returned'].includes(r.status))
      .reduce((sum:number, r:any) => sum + Number(r.collectedAmount ? 0 : (r.totalAmount || 0)), 0);
  }
}


