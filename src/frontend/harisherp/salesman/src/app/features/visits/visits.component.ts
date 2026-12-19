import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';
import { SfaDataService } from '../sfa-data.service';
import { SfaSyncService } from '../sfa-sync.service';

@Component({
  selector: 'app-visits', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Visits</h1><p>Plan today’s route, check in on site, and close with an outcome.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>

    <div class="card">
      <div class="card-head"><div><h2>Plan a visit</h2><p class="muted" style="margin:4px 0 0">Pick an assigned customer.</p></div></div>
      <div class="search">
        <select [(ngModel)]="selectedCustomerId" style="flex:1">
          <option value="">Select customer...</option>
          <option *ngFor="let c of customers" [value]="c.id">{{c.name}}{{c.city ? ' — ' + c.city : ''}}</option>
        </select>
        <button class="btn primary" (click)="plan()" [disabled]="!selectedCustomerId || busy">Plan visit</button>
      </div>
      <div class="muted" style="font-size:12px;margin-top:8px" *ngIf="selectedCustomer() as c">
        <span *ngIf="c.latitude != null && c.longitude != null">Customer geo: {{c.latitude}}, {{c.longitude}} · <a [href]="mapUrl(c)" target="_blank" rel="noopener">Map</a>. Geofence applies when config radius is set.</span>
        <span *ngIf="c.latitude == null || c.longitude == null">No customer lat/lng saved; GPS may be required, but geofence radius cannot be checked.</span>
      </div>
      <div class="muted" style="font-size:12px" *ngIf="!customers.length">No assigned customers loaded. Assign customers in More → Admin setup, or refresh.</div>
    </div>

    <div class="card">
      <div class="card-head"><div><h2>Today</h2><p class="muted" style="margin:4px 0 0">{{today | date:'EEEE, d MMMM'}} · {{visits.length}} visit(s)</p></div><button class="btn sm" (click)="load()">Refresh</button></div>
      <div class="list" *ngIf="visits.length; else empty">
        <div class="row stack" *ngFor="let v of visits">
          <div style="flex:1">
            <div class="row-title">{{v.clientName || 'Customer'}}</div>
            <div class="row-sub">{{v.plannedAt | date:'shortTime'}} · <span class="badge" [class.info]="v.status==='planned'" [class.warn]="v.status==='checked-in'" [class.ok]="v.status==='completed'">{{v.status}}</span>
              <span *ngIf="v.outcome"> · {{v.outcome}}</span><span *ngIf="v._queued" class="badge warn" style="margin-left:6px">queued</span></div>
            <div class="row-sub" *ngIf="v.notes">{{v.notes}}</div>
          </div>
          <div class="actions">
            <button class="btn sm" (click)="checkIn(v)" [disabled]="v.checkedInAt || busy">Check in</button>
            <button class="btn sm primary" (click)="checkOut(v)" [disabled]="!v.checkedInAt || v.checkedOutAt || busy">Complete</button>
          </div>
        </div>
      </div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading visits...' : 'No visits planned for today.'}}</div></ng-template>
    </div>
  </div>`
})
export class VisitsComponent implements OnInit {
  visits: any[] = []; customers: any[] = []; selectedCustomerId = '';
  msg = ''; err = ''; busy = false; loading = true; today = new Date();
  constructor(private api: SfaService, public data: SfaDataService, private sync: SfaSyncService) {}
  ngOnInit() { this.load(); this.loadCustomers(); }
  loadCustomers() { this.api.myCustomers().subscribe({ next: (r: any) => this.customers = r || [], error: (e: any) => { this.err = m(e) || 'Could not load customers.'; } }); }
  selectedCustomer() { return this.customers.find(c => c.id === this.selectedCustomerId); }
  mapUrl(c: any) { return 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(c.latitude + ',' + c.longitude); }
  load() { this.loading = true; const d = new Date().toISOString().slice(0, 10); this.api.myVisits(d, d).subscribe({ next: (r: any) => { this.visits = r || []; this.loading = false; }, error: (e: any) => { this.err = m(e); this.loading = false; } }); }
  plan() {
    if (!this.selectedCustomerId) return; this.busy = true; this.err = ''; this.msg = '';
    this.api.planVisit({ clientId: this.selectedCustomerId, plannedAt: new Date().toISOString() }).subscribe({
      next: () => { this.msg = 'Visit planned.'; this.selectedCustomerId = ''; this.busy = false; this.load(); this.data.loadDashboard(); },
      error: (e: any) => { this.err = m(e); this.busy = false; }
    });
  }
  checkIn(v: any) {
    this.busy = true; this.err = ''; this.msg = '';
    this.withLocation((lat, lng, geoErr) => {
      if (!lat && !lng && geoErr) { this.msg = 'Location unavailable (' + geoErr + '). Trying without GPS; server will enforce if required.'; }
      this.api.checkIn(v.id, lat, lng).subscribe({
        next: () => { this.msg = 'Checked in.'; this.busy = false; this.load(); },
        error: (e: any) => { if (offline(e)) { this.queue('visit-checkin', v.id, { visitId: v.id, lat, lng }); v.checkedInAt = new Date().toISOString(); v.status = 'checked-in'; v._queued = true; this.msg = 'Offline: check-in queued for sync.'; this.busy = false; } else { this.err = m(e); this.busy = false; } }
      });
    });
  }
  checkOut(v: any) {
    const outcome = prompt('Outcome (e.g. met, order placed, no requirement, follow-up)', 'met') || 'met';
    const notes = prompt('Notes (optional)', v.notes || '') || '';
    this.busy = true; this.err = ''; this.msg = '';
    this.withLocation((lat, lng, geoErr) => {
      if (!lat && !lng && geoErr) { this.msg = 'Location unavailable (' + geoErr + '). Trying without GPS; server will enforce if required.'; }
      this.api.checkOut(v.id, { lat, lng, outcome, notes }).subscribe({
        next: () => { this.msg = 'Visit completed.'; this.busy = false; this.load(); this.data.loadDashboard(); },
        error: (e: any) => { if (offline(e)) { this.queue('visit-checkout', v.id, { visitId: v.id, lat, lng, outcome, notes }); v.checkedOutAt = new Date().toISOString(); v.status = 'completed'; v.outcome = outcome; v.notes = notes; v._queued = true; this.msg = 'Offline: check-out queued for sync.'; this.busy = false; } else { this.err = m(e); this.busy = false; } }
      });
    });
  }
  private queue(entityType: string, entityId: string, payload: any) { this.sync.enqueue({ entityType, entityId, operationType: 'update', payload }); }
  private withLocation(fn: (lat?: string, lng?: string, err?: string) => void) {
    if (!navigator.geolocation) { fn(undefined, undefined, 'Geolocation not supported on this device'); return; }
    navigator.geolocation.getCurrentPosition(
      p => fn(String(p.coords.latitude), String(p.coords.longitude)),
      e => fn(undefined, undefined, e?.message || 'permission denied/unavailable'),
      { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 }
    );
  }
}
function offline(e: any): boolean { return !navigator.onLine || e?.status === 0; }
function m(e: any): string { return e?.error?.error || e?.error?.message || e?.message || 'Request failed.'; }
