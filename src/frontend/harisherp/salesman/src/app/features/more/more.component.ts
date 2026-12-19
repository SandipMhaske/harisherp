import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { SfaDataService } from '../sfa-data.service';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';
import { AuthService } from '../../core/auth/auth.service';
import { SfaDeviceService } from '../../core/sfa-device.service';

@Component({
  selector: 'app-more', standalone: true, imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="page">
    <div class="page-head"><h1>More</h1><p>Profile, sync, and tenant setup.</p></div>
    <div class="card"><div class="card-head"><h2>Modules</h2></div><div class="actions" style="flex-wrap:wrap"><a class="btn" routerLink="/collections">Collections</a><a class="btn" routerLink="/leads">Leads</a><a class="btn" routerLink="/expenses">Expenses</a><a class="btn" routerLink="/returns">Returns</a><a class="btn" routerLink="/issues">Issues</a></div></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>

    <div class="card">
      <div class="card-head"><h2>Profile</h2><span class="badge" [class.ok]="data.profile" [class.warn]="!data.profile">{{data.profile ? 'Active' : 'No assignment'}}</span></div>
      <div class="list">
        <div class="row"><div><div class="row-title">{{data.profile?.employeeName || auth.userName}}</div><div class="row-sub">Tenant {{auth.tenantKey || 'n/a'}}<span *ngIf="data.profile"> · Code {{data.profile.salesmanCode || '-'}}</span></div></div></div>
        <div class="row"><div><div class="row-title">Device</div><div class="row-sub">{{device.id}}</div></div></div>
      </div>
    </div>

    <div class="card">
      <div class="card-head"><div><h2>Sync</h2><p class="muted" style="margin:4px 0 0">Pending operations queued on this device.</p></div><span class="badge" [class.warn]="sync.pendingCount()||sync.failedCount()" [class.info]="!sync.pendingCount() && !sync.failedCount()">{{sync.pendingCount()}} pending · {{sync.failedCount()}} failed</span></div>
      <p class="muted" style="margin-top:0">Visit check-in/out and leads can queue offline. Orders/collections post live (server validates). Failed items show the reason.</p>
      <div class="actions"><button class="btn primary" (click)="pushSync()" [disabled]="busy || !sync.list().length">Push pending</button><button class="btn" (click)="sync.clearFailed()" [disabled]="!sync.failedCount()">Clear failed</button><button class="btn" (click)="refresh()">Refresh profile</button></div>
      <div class="list" *ngIf="sync.list().length" style="margin-top:12px">
        <div class="row" *ngFor="let r of sync.list()">
          <div><div class="row-title">{{r.entityType}} · {{r.operationType}}</div><div class="row-sub">{{r.clientTimestamp | date:'short'}} <span *ngIf="r.error" style="color:#b91c1c">· {{r.error}}</span></div></div>
          <div class="actions"><span class="badge" [class.ok]="r.status==='applied'||r.status==='duplicate'" [class.bad]="r.status==='failed'" [class.warn]="r.status==='pending'">{{r.status || 'pending'}}</span><button class="btn sm" *ngIf="r.status==='failed'" (click)="sync.retry(r.id)">Retry</button><button class="btn sm" (click)="sync.remove(r.id)">Remove</button></div>
        </div>
      </div>
      <div *ngIf="lastSync.length" style="margin-top:12px">
        <div class="row" *ngFor="let r of lastSync"><div><div class="row-title">Last push: {{r.operationId}}</div><div class="row-sub">{{r.error || 'OK'}}</div></div><span class="badge" [class.ok]="r.status==='applied'||r.status==='duplicate'" [class.bad]="r.status==='failed'">{{r.status}}</span></div>
      </div>
    </div>

    <div class="card">
      <div class="card-head"><div><h2>Admin setup</h2><p class="muted" style="margin:4px 0 0">Owner/Admin only. Creates tenant-scoped SFA records.</p></div><button class="btn sm" (click)="loadAdmin()">Load</button></div>
      <div *ngIf="adminErr" class="msg error">{{adminErr}}</div>

      <div *ngIf="config" class="list" style="margin-bottom:14px">
        <div class="row"><div class="row-title">SFA enabled</div><label><input type="checkbox" [(ngModel)]="config.sfaEnabled" /> Enabled</label></div>
        <div class="row"><div class="row-title">GPS required at check-in / check-out</div><div class="actions"><label><input type="checkbox" [(ngModel)]="config.gpsCheckInRequired" /> Check-in</label><label><input type="checkbox" [(ngModel)]="config.gpsCheckOutRequired" /> Check-out</label></div></div>
        <div class="row"><div class="row-title">Geofence radius (meters)</div><input type="number" min="0" style="width:120px" [(ngModel)]="config.visitRadiusMeters" /></div>
        <div class="row"><div class="row-title">Offline orders / collections</div><div class="actions"><label><input type="checkbox" [(ngModel)]="config.allowOfflineOrders" /> Orders</label><label><input type="checkbox" [(ngModel)]="config.allowOfflineCollections" /> Collections</label></div></div>
        <div class="actions"><button class="btn primary sm" (click)="saveConfig()">Save config</button></div>
      </div>

      <div class="section-title">Add salesman assignment</div>
      <div class="form-grid">
        <div class="field"><label>Employee</label><select [(ngModel)]="newAssignment.employeeId"><option value="">Select employee...</option><option *ngFor="let e of employees" [value]="e.id">{{e.name}}</option></select></div>
        <div class="field"><label>Salesman code</label><input [(ngModel)]="newAssignment.salesmanCode" placeholder="e.g. S01" /></div>
        <div class="field"><label>Branch</label><select [(ngModel)]="newAssignment.branchId"><option value="">(none)</option><option *ngFor="let b of branches" [value]="b.id">{{b.name}}</option></select></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn primary" (click)="createAssignment()">Create assignment</button></div>
      </div>

      <div class="section-title">Add territory / route</div>
      <div class="form-grid">
        <div class="field"><label>Territory code</label><input [(ngModel)]="newTerritory.code" /></div>
        <div class="field"><label>Territory name</label><input [(ngModel)]="newTerritory.name" /></div>
        <div class="field"><label>City/area</label><input [(ngModel)]="newTerritory.city" /></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn" (click)="createTerritory()">Add territory</button></div>
        <div class="field"><label>Route code</label><input [(ngModel)]="newRoute.code" /></div>
        <div class="field"><label>Route name</label><input [(ngModel)]="newRoute.name" /></div>
        <div class="field"><label>Salesman</label><select [(ngModel)]="newRoute.salesmanAssignmentId"><option value="">(none)</option><option *ngFor="let a of assignments" [value]="a.id">{{a.employeeName || a.salesmanCode}}</option></select></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn" (click)="createRoute()">Add route</button></div>
      </div>

      <div class="section-title">Assign customer</div>
      <div class="form-grid">
        <div class="field"><label>Salesman</label><select [(ngModel)]="newCustomerAssignment.salesmanAssignmentId"><option value="">Select...</option><option *ngFor="let a of assignments" [value]="a.id">{{a.employeeName || a.salesmanCode}}</option></select></div>
        <div class="field"><label>Customer</label><select [(ngModel)]="newCustomerAssignment.clientId"><option value="">Select...</option><option *ngFor="let c of allCustomers" [value]="c.id">{{c.name}}</option></select></div>
        <div class="field"><label>Route (optional)</label><select [(ngModel)]="newCustomerAssignment.routeId"><option value="">(none)</option><option *ngFor="let r of routes" [value]="r.id">{{r.name}}</option></select></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn primary" (click)="assignCustomer()">Assign</button></div>
      </div>

      <div class="section-title">Customer geo (for geofence)</div>
      <div class="form-grid">
        <div class="field span2"><label>Customer</label><select [(ngModel)]="geo.clientId"><option value="">Select...</option><option *ngFor="let c of allCustomers" [value]="c.id">{{c.name}}</option></select></div>
        <div class="field"><label>Latitude</label><input [(ngModel)]="geo.latitude" placeholder="e.g. 18.5204" /></div>
        <div class="field"><label>Longitude</label><input [(ngModel)]="geo.longitude" placeholder="e.g. 73.8567" /></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn" (click)="captureGeo()">Use my location</button></div>
        <div class="field" style="justify-content:flex-end"><label>&nbsp;</label><button class="btn primary" (click)="saveGeo()">Save geo</button></div>
      </div>
      <p class="muted" style="margin:8px 0 0;font-size:12px">Geofence radius is enforced on check-in only when tenant config radius &gt; 0 and the customer has lat/lng.</p>

      <div class="section-title">Assignments</div>
      <div class="list" *ngIf="assignments.length; else noA"><div class="row" *ngFor="let a of assignments"><div><div class="row-title">{{a.employeeName || a.employeeId}}</div><div class="row-sub">{{a.salesmanCode || 'No code'}} · {{a.status}}</div></div><span class="badge ok">{{a.status}}</span></div></div>
      <ng-template #noA><div class="empty">No assignments loaded.</div></ng-template>

      <div class="section-title">Devices</div>
      <div class="list" *ngIf="devices.length; else noD"><div class="row" *ngFor="let d of devices"><div><div class="row-title">{{d.deviceName || d.deviceId}}</div><div class="row-sub">{{d.userId}} · {{d.lastSyncAt | date:'short'}}</div></div><div class="actions"><span class="badge" [class.bad]="d.revoked" [class.ok]="!d.revoked">{{d.revoked ? 'Revoked' : 'Active'}}</span><button class="btn sm" *ngIf="!d.revoked" (click)="revokeDevice(d)">Revoke</button></div></div></div>
      <ng-template #noD><div class="empty">No devices loaded.</div></ng-template>

      <div class="section-title">Manager dashboard</div>
      <p class="muted" style="margin:0 0 8px">Visible to Owner/Admin/Manager. Shows active salesmen in scope.</p>
      <div class="actions" style="margin-bottom:8px"><button class="btn sm" (click)="loadManager()">Load team</button></div>
      <div class="list" *ngIf="team.length; else noT"><div class="row" *ngFor="let t of team"><div><div class="row-title">{{t.employeeName}}</div><div class="row-sub">Customers {{t.assignedCustomers}} · Visits {{t.visitsCompletedToday}}/{{t.visitsToday}} · Sales ₹{{t.monthSales | number:'1.0-0'}} · Coll ₹{{t.monthCollections | number:'1.0-0'}}</div></div><span class="badge info">₹{{t.outstanding | number:'1.0-0'}} due</span></div></div>
      <ng-template #noT><div class="empty">No team data loaded.</div></ng-template>

      <div class="section-title">Targets</div>
      <div class="form-grid">
        <div class="field"><label>Salesman</label><select [(ngModel)]="newTarget.salesmanAssignmentId"><option value="">Select...</option><option *ngFor="let a of assignments" [value]="a.id">{{a.employeeName || a.salesmanCode}}</option></select></div>
        <div class="field"><label>Period</label><select [(ngModel)]="newTarget.periodType"><option value="monthly">Monthly</option><option value="weekly">Weekly</option></select></div>
        <div class="field"><label>Period start</label><input type="date" [(ngModel)]="newTarget.periodStart" /></div>
        <div class="field"><label>Period end</label><input type="date" [(ngModel)]="newTarget.periodEnd" /></div>
        <div class="field"><label>Sales target</label><input type="number" [(ngModel)]="newTarget.salesTargetAmount" /></div>
        <div class="field"><label>Collection target</label><input type="number" [(ngModel)]="newTarget.collectionTargetAmount" /></div>
      </div>
      <div class="actions"><button class="btn sm primary" (click)="saveTarget()">Save target</button></div>

      <div class="section-title">Leads awaiting approval</div>
      <div class="list" *ngIf="leads.length; else noL">
        <div class="row stack" *ngFor="let l of leads">
          <div><div class="row-title">{{l.businessName}}</div><div class="row-sub">{{l.contactName || 'No contact'}}<span *ngIf="l.phone"> · {{l.phone}}</span> · {{l.status}}</div></div>
          <div class="actions"><button class="btn sm primary" (click)="approveLead(l)" [disabled]="l.status==='approved'">Approve</button><button class="btn sm" (click)="rejectLead(l)" [disabled]="l.status==='rejected'">Reject</button></div>
        </div>
      </div>
      <ng-template #noL><div class="empty">No leads loaded.</div></ng-template>
    </div>
  </div>`
})
export class MoreComponent {
  msg=''; err=''; adminErr=''; busy=false; lastSync: any[] = [];
  config: any = null; employees: any[] = []; branches: any[] = []; assignments: any[] = []; territories: any[] = []; routes: any[] = []; allCustomers: any[] = []; leads: any[] = []; devices: any[] = []; team: any[] = [];
  newAssignment: any = { employeeId:'', salesmanCode:'', branchId:'' };
  newTerritory: any = { code:'', name:'', city:'' };
  newRoute: any = { code:'', name:'', salesmanAssignmentId:'' };
  newCustomerAssignment: any = { salesmanAssignmentId:'', clientId:'', routeId:'' };
  geo: any = { clientId:'', latitude:'', longitude:'' };
  newTarget: any = { salesmanAssignmentId:'', periodType:'monthly', periodStart: new Date().toISOString().slice(0,10), periodEnd: new Date(new Date().getFullYear(), new Date().getMonth()+1, 0).toISOString().slice(0,10), salesTargetAmount:0, collectionTargetAmount:0, newCustomerTarget:0, notes:'' };

  constructor(public auth: AuthService, public data: SfaDataService, private api: SfaService, public sync: SfaSyncService, public device: SfaDeviceService, private http: HttpClient) {}

  refresh() { this.data.refresh(); this.msg='Refreshed.'; }
  pushSync() {
    const ops = this.sync.list();
    if (!ops.length) return;
    this.busy = true; this.err=''; this.msg='';
    this.api.syncPush(this.device.id, ops.map(o => ({ operationId: o.id, deviceId: this.device.id, entityType: o.entityType, entityId: o.entityId, operationType: o.operationType, clientTimestamp: o.clientTimestamp, payload: o.payload }))).subscribe({
      next: (r: any[]) => { this.lastSync = r || []; this.sync.mark(r || []); this.msg = 'Sync complete.'; this.busy=false; },
      error: (e: any) => { this.err = e?.error?.error || e?.message || 'Sync failed.'; this.busy=false; }
    });
  }

  loadAdmin() {
    this.adminErr=''; this.msg='';
    this.api.config().subscribe({ next: (r: any) => this.config = r, error: (e: any) => this.adminErr = msg(e) });
    this.api.assignments().subscribe({ next: (r: any) => this.assignments = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load assignments.'; } });
    this.api.territories().subscribe({ next: (r: any) => this.territories = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load territories.'; } });
    this.api.routes().subscribe({ next: (r: any) => this.routes = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load routes.'; } });
    this.api.leads().subscribe({ next: (r: any) => this.leads = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load leads.'; } });
    this.api.devices().subscribe({ next: (r: any) => this.devices = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load devices.'; } });
    this.http.get<any[]>('/api/staff/employees').subscribe({ next: r => this.employees = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load employees.'; } });
    this.http.get<any[]>('/api/branches').subscribe({ next: r => this.branches = r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load branches.'; } });
    this.http.get<any>('/api/clients?page=1&pageSize=200').subscribe({ next: r => this.allCustomers = r?.items || r || [], error: (e: any) => { this.adminErr = msg(e) || 'Could not load customers.'; } });
  }

  saveConfig() { if (!this.config) return; this.api.saveConfig(this.config).subscribe({ next: r => { this.config=r; this.msg='Config saved.'; }, error: e => this.adminErr = msg(e) }); }
  createAssignment() { if (!this.newAssignment.employeeId) { this.adminErr='Select an employee.'; return; } this.api.saveAssignment(this.newAssignment).subscribe({ next: () => { this.msg='Assignment created.'; this.newAssignment={employeeId:'',salesmanCode:'',branchId:''}; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  createTerritory() { if (!this.newTerritory.name) { this.adminErr='Territory name required.'; return; } this.api.saveTerritory({ ...this.newTerritory, active: true }).subscribe({ next: () => { this.msg='Territory created.'; this.newTerritory={code:'',name:'',city:''}; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  createRoute() { if (!this.newRoute.name) { this.adminErr='Route name required.'; return; } this.api.saveRoute({ ...this.newRoute, active: true, stops: [] }).subscribe({ next: () => { this.msg='Route created.'; this.newRoute={code:'',name:'',salesmanAssignmentId:''}; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  assignCustomer() { if (!this.newCustomerAssignment.salesmanAssignmentId || !this.newCustomerAssignment.clientId) { this.adminErr='Select salesman and customer.'; return; } this.api.assignCustomer({ ...this.newCustomerAssignment, active: true }).subscribe({ next: () => { this.msg='Customer assigned.'; this.newCustomerAssignment={salesmanAssignmentId:'',clientId:'',routeId:''}; }, error: e => this.adminErr = msg(e) }); }
  approveLead(l: any) { this.api.approveLead(l.id).subscribe({ next: () => { this.msg='Lead approved and customer created.'; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  rejectLead(l: any) { const reason = prompt('Reason for rejection', '') || ''; this.api.rejectLead(l.id, reason).subscribe({ next: () => { this.msg='Lead rejected.'; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  revokeDevice(d: any) { if (!confirm('Revoke this device?')) return; this.api.revokeDevice(d.id).subscribe({ next: () => { this.msg='Device revoked.'; this.loadAdmin(); }, error: e => this.adminErr = msg(e) }); }
  loadManager() { this.api.managerDashboard().subscribe({ next: (r: any[]) => { this.team = r || []; this.msg='Team loaded.'; }, error: (e: any) => this.adminErr = msg(e) }); }
  captureGeo() { if (!navigator.geolocation) { this.adminErr='Geolocation not supported.'; return; } navigator.geolocation.getCurrentPosition(p => { this.geo.latitude = String(p.coords.latitude); this.geo.longitude = String(p.coords.longitude); this.msg='Location captured.'; }, e => this.adminErr = e?.message || 'Location unavailable.', { enableHighAccuracy:true, timeout:10000 }); }
  saveGeo() { if (!this.geo.clientId) { this.adminErr='Select a customer.'; return; } const lat = this.geo.latitude === '' ? null : Number(this.geo.latitude); const lng = this.geo.longitude === '' ? null : Number(this.geo.longitude); this.api.saveCustomerGeo(this.geo.clientId, { latitude: lat, longitude: lng }).subscribe({ next: () => { this.msg='Customer geo saved.'; this.loadAdmin(); }, error: (e: any) => this.adminErr = msg(e) }); }
  saveTarget() { if (!this.newTarget.salesmanAssignmentId) { this.adminErr='Select salesman.'; return; } this.api.saveTarget({ ...this.newTarget, periodStart: new Date(this.newTarget.periodStart).toISOString(), periodEnd: new Date(this.newTarget.periodEnd).toISOString() }).subscribe({ next: () => { this.msg='Target saved.'; }, error: (e: any) => this.adminErr = msg(e) }); }
}
function msg(e: any): string { return e?.error?.error || e?.error?.message || e?.message || 'Request failed.'; }
