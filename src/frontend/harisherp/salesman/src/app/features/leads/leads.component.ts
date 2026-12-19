import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';

@Component({
  selector: 'app-leads', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Leads</h1><p>Capture a prospect. Approved leads become ERP customers.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>

    <div class="card">
      <div class="card-head"><h2>New lead</h2></div>
      <div class="form-grid">
        <div class="field span2"><label>Business name *</label><input [(ngModel)]="lead.businessName" placeholder="Shop / business name" /></div>
        <div class="field"><label>Contact name</label><input [(ngModel)]="lead.contactName" /></div>
        <div class="field"><label>Phone</label><input [(ngModel)]="lead.phone" /></div>
        <div class="field"><label>Email</label><input [(ngModel)]="lead.email" /></div>
        <div class="field"><label>GSTIN</label><input [(ngModel)]="lead.gstin" /></div>
        <div class="field"><label>City</label><input [(ngModel)]="lead.city" /></div>
        <div class="field"><label>State</label><input [(ngModel)]="lead.state" /></div>
        <div class="field"><label>PIN</label><input [(ngModel)]="lead.pin" /></div>
        <div class="field span2"><label>Address</label><textarea [(ngModel)]="lead.address"></textarea></div>
      </div>
      <div class="actions"><button class="btn primary" (click)="submit()" [disabled]="busy">Submit lead</button></div>
    </div>

    <div class="card">
      <div class="card-head"><div><h2>My leads</h2></div><button class="btn sm" (click)="load()">Refresh</button></div>
      <div class="list" *ngIf="rows.length; else empty">
        <div class="row" *ngFor="let l of rows">
          <div>
            <div class="row-title">{{l.businessName}}</div>
            <div class="row-sub">{{l.contactName || 'No contact'}}<span *ngIf="l.phone"> · {{l.phone}}</span><span *ngIf="l.city"> · {{l.city}}</span></div>
          </div>
          <span class="badge" [class.info]="l.status==='submitted' || l.status==='draft'" [class.ok]="l.status==='approved'" [class.bad]="l.status==='rejected'">{{l.status}}</span>
        </div>
      </div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading leads...' : 'No leads yet.'}}</div></ng-template>
    </div>
  </div>`
})
export class LeadsComponent implements OnInit {
  rows: any[] = []; msg=''; err=''; busy=false; loading=true;
  lead: any = { businessName:'', contactName:'', phone:'', email:'', gstin:'', address:'', city:'', state:'', pin:'' };
  constructor(private api: SfaService) {}
  ngOnInit() { this.load(); }
  load() { this.loading = true; this.api.leads().subscribe({ next: r => { this.rows = r || []; this.loading = false; }, error: (e:any) => { this.err = e?.error?.error || e?.message || 'Failed to load leads.'; this.loading = false; } }); }
  submit() {
    if (!this.lead.businessName?.trim()) { this.err='Business name is required.'; return; }
    this.busy=true; this.err=''; this.msg='';
    this.api.createLead(this.lead).subscribe({
      next: () => { this.msg='Lead submitted for approval.'; this.busy=false; this.lead={ businessName:'', contactName:'', phone:'', email:'', gstin:'', address:'', city:'', state:'', pin:'' }; this.load(); },
      error: e => { this.err=e?.error?.error || e?.message || 'Failed to submit lead.'; this.busy=false; }
    });
  }
}
