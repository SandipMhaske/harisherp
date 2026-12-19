import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { SfaService } from '../salesman/sfa.service';

@Component({
  selector: 'app-customers', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Customers</h1><p>Assigned accounts for this salesman.</p></div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="card">
      <div class="search">
        <input [(ngModel)]="q" (keyup.enter)="load()" placeholder="Search name or phone" />
        <button class="btn" (click)="load()">Search</button>
      </div>
      <div class="list" *ngIf="rows.length; else empty">
        <div class="row" *ngFor="let c of rows">
          <div>
            <div class="row-title">{{c.name}}</div>
            <div class="row-sub">{{c.phone || 'No phone'}}<span *ngIf="c.city"> · {{c.city}}</span><span *ngIf="c.route"> · {{c.route}}</span></div>
            <div class="row-sub" *ngIf="c.address">{{c.address}}</div>
            <div class="row-sub" *ngIf="c.latitude != null && c.longitude != null">Geo: {{c.latitude}}, {{c.longitude}} <a [href]="mapUrl(c)" target="_blank" rel="noopener">Map</a></div>
            <div class="row-sub" *ngIf="c.creditLimit != null">Credit limit: ₹{{c.creditLimit | number:'1.0-2'}}</div>
          </div>
          <div class="actions">
            <a class="btn sm" *ngIf="c.phone" [href]="'tel:' + c.phone">Call</a>
            <button class="btn sm primary" (click)="planVisit(c)">Plan visit</button>
          </div>
        </div>
      </div>
      <ng-template #empty><div class="empty">No assigned customers found.</div></ng-template>
    </div>
  </div>`
})
export class CustomersComponent implements OnInit {
  rows: any[] = []; q = ''; err = '';
  constructor(private api: SfaService, private router: Router) {}
  ngOnInit() { this.load(); }
  load() { this.api.myCustomers(this.q).subscribe({ next: (r: any) => this.rows = r || [], error: (e: any) => this.err = e?.error?.error || e?.message || 'Failed to load customers.' }); }
  mapUrl(c: any) { return 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(c.latitude + ',' + c.longitude); }
  planVisit(c: any) {
    this.api.planVisit({ clientId: c.id, plannedAt: new Date().toISOString() }).subscribe({
      next: () => this.router.navigate(['/visits']),
      error: (e: any) => this.err = e?.error?.error || e?.message || 'Could not plan visit.'
    });
  }
}
