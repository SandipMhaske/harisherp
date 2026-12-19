import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { SfaDataService } from '../sfa-data.service';
import { SfaService } from '../salesman/sfa.service';

@Component({
  selector: 'app-home', standalone: true, imports: [CommonModule],
  template: `
  <div class="page">
    <div class="page-head">
      <h1>Good day{{ data.profile?.employeeName ? ', ' + firstName(data.profile.employeeName) : '' }}</h1>
      <p>{{ today | date:'EEEE, d MMMM y' }} · <span *ngIf="data.profile">Assigned salesman</span><span *ngIf="!data.profile">No active assignment</span></p>
    </div>

    <div *ngIf="!data.profile" class="card">
      <div class="card-head"><div><h2>Setup needed</h2><p class="muted" style="margin:4px 0 0">This login has no active salesman assignment in this tenant.</p></div></div>
      <p class="muted">Ask an Owner/Admin to open <b>More → Admin setup</b> and assign your employee to a salesman profile.</p>
      <div class="actions"><button class="btn primary" (click)="go('/more')">Open admin setup</button><button class="btn" (click)="data.refresh()">Refresh</button></div>
    </div>

    <div class="stats">
      <div class="stat"><div class="label">Month sales</div><div class="value">₹{{ (data.dashboard?.monthSales || 0) | number:'1.0-0' }}</div><div class="meta">Assigned customers only</div></div>
      <div class="stat"><div class="label">Collections</div><div class="value">₹{{ (data.dashboard?.monthCollections || 0) | number:'1.0-0' }}</div><div class="meta">This month</div></div>
      <div class="stat"><div class="label">Visits today</div><div class="value">{{ data.dashboard?.visitsCompletedToday || 0 }} / {{ data.dashboard?.visitsToday || 0 }}</div><div class="meta">Completed / planned</div></div>
      <div class="stat"><div class="label">Outstanding</div><div class="value">₹{{ (data.dashboard?.outstanding || 0) | number:'1.0-0' }}</div><div class="meta">Assigned customers</div></div>
    </div>

    <div class="card">
      <div class="card-head"><div><h2>Today's progress</h2><p class="muted" style="margin:4px 0 0">Visits and field activity for the current day.</p></div><span class="badge info">{{ data.dashboard?.assignedCustomers || 0 }} customers</span></div>
      <div class="progress"><span [style.width.%]="progress()"></span></div>
      <div class="kpi-row">
        <span class="kpi"><b>{{ data.dashboard?.visitsToday || 0 }}</b> planned</span>
        <span class="kpi"><b>{{ data.dashboard?.visitsCompletedToday || 0 }}</b> completed</span>
        <span class="kpi"><b>{{ data.dashboard?.openOrders || 0 }}</b> open orders</span>
      </div>
    </div>

    <div class="section-title">Quick actions</div>
    <div class="quick">
      <button (click)="startDay()"><div class="qicon">▶</div><span class="qtitle">{{attendance?.startAt && !attendance?.endAt ? 'Day started' : 'Start day'}}</span><span class="qsub">{{attendance?.startAt ? ('In ' + (attendance.startAt | date:'shortTime')) : 'Punch in with GPS'}}</span></button>
      <button (click)="endDay()"><div class="qicon">■</div><span class="qtitle">End day</span><span class="qsub">{{attendance?.endAt ? ('Out ' + (attendance.endAt | date:'shortTime')) : 'Punch out'}}</span></button>
      <button (click)="go('/visits')"><div class="qicon">◎</div><span class="qtitle">Visits</span><span class="qsub">Plan, check in, complete</span></button>
      <button (click)="go('/orders')"><div class="qicon">▣</div><span class="qtitle">Orders</span><span class="qsub">Book and view orders</span></button>
      <button (click)="go('/collections')"><div class="qicon">₹</div><span class="qtitle">Collect</span><span class="qsub">Post a receipt</span></button>
      <button (click)="go('/leads')"><div class="qicon">+</div><span class="qtitle">Lead</span><span class="qsub">Capture prospect</span></button>
      <button (click)="go('/expenses')"><div class="qicon">≡</div><span class="qtitle">Expense</span><span class="qsub">Submit claim</span></button>
      <button (click)="go('/returns')"><div class="qicon">↩</div><span class="qtitle">Return</span><span class="qsub">Submit return</span></button>
    </div>
    <div *ngIf="msg" class="msg ok" style="margin-top:10px">{{msg}}</div>
    <div *ngIf="err" class="msg error" style="margin-top:10px">{{err}}</div>

    <div class="card" style="margin-top:16px" *ngIf="targets.length">
      <div class="card-head"><div><h2>My targets</h2><p class="muted" style="margin:4px 0 0">Current period targets.</p></div></div>
      <div class="list"><div class="row" *ngFor="let t of targets"><div><div class="row-title">{{t.periodType | titlecase}} target</div><div class="row-sub">Sales ₹{{t.salesTargetAmount | number:'1.0-0'}} · Collection ₹{{t.collectionTargetAmount | number:'1.0-0'}} · New customers {{t.newCustomerTarget}}</div></div></div></div>
    </div>
  </div>`
})
export class HomeComponent implements OnInit {
  today = new Date();
  attendance: any = null; targets: any[] = []; msg = ''; err = '';
  constructor(public data: SfaDataService, private router: Router, private api: SfaService) {}
  ngOnInit() {
    this.api.attendanceToday().subscribe({ next: (r: any) => this.attendance = r, error: () => { this.err = 'Could not load today\'s attendance.'; } });
    this.api.myTargets().subscribe({ next: (r: any) => this.targets = r || [], error: () => { this.err = 'Could not load targets.'; } });
  }
  go(path: string) { this.router.navigate([path]); }
  progress() { const t = this.data.dashboard?.visitsToday || 0; const d = this.data.dashboard?.visitsCompletedToday || 0; return t ? Math.min(100, Math.round((d / t) * 100)) : 0; }
  firstName(name: string) { return (name || '').trim().split(/\s+/)[0] || name; }
  startDay() {
    this.err=''; this.msg='';
    this.withLocation((lat,lng,geoErr)=> {
      if (geoErr) this.msg = 'Location not captured (' + geoErr + '). Starting day without GPS.';
      this.api.attendanceStart({ lat, lng }).subscribe({ next: (r:any)=>{ this.attendance=r; this.msg = (geoErr ? 'Day started without GPS. ' : 'Day started.'); }, error: (e:any)=> this.err=e?.error?.error || e?.message || 'Could not start day.' });
    });
  }
  endDay() {
    this.err=''; this.msg='';
    this.withLocation((lat,lng,geoErr)=> {
      if (geoErr) this.msg = 'Location not captured (' + geoErr + '). Ending day without GPS.';
      this.api.attendanceEnd({ lat, lng }).subscribe({ next: (r:any)=>{ this.attendance=r; this.msg = (geoErr ? 'Day ended without GPS. ' : 'Day ended.'); }, error: (e:any)=> this.err=e?.error?.error || e?.message || 'Could not end day.' });
    });
  }
  private withLocation(fn: (lat?: string, lng?: string, err?: string) => void) {
    if (!navigator.geolocation) { fn(undefined, undefined, 'not supported on this device'); return; }
    navigator.geolocation.getCurrentPosition(
      p => fn(String(p.coords.latitude), String(p.coords.longitude)),
      e => fn(undefined, undefined, e?.message || 'permission denied/unavailable'),
      { enableHighAccuracy: true, timeout: 8000 }
    );
  }
}
