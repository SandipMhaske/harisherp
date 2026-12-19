import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';

@Component({
  selector: 'app-issues', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Issues / complaints</h1><p>Log customer complaints or field issues for follow-up.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="card">
      <div class="form-grid">
        <div class="field"><label>Type</label><select [(ngModel)]="form.type"><option value="complaint">Complaint</option><option value="competitor">Competitor</option><option value="stock">Stock issue</option><option value="other">Other</option></select></div>
        <div class="field"><label>Customer (optional)</label><select [(ngModel)]="form.clientId"><option value="">(none)</option><option *ngFor="let c of customers" [value]="c.id">{{c.name}}</option></select></div>
        <div class="field span2"><label>Subject *</label><input [(ngModel)]="form.subject" placeholder="Short subject" /></div>
        <div class="field span2"><label>Details</label><textarea [(ngModel)]="form.details"></textarea></div>
      </div>
      <div class="actions"><button class="btn primary" (click)="save()" [disabled]="busy || !form.subject">Submit</button></div>
      <p class="muted" style="margin:12px 0 0;font-size:12px">Offline: issue is queued and synced later.</p>
    </div>
    <div class="card"><div class="card-head"><h2>My issues</h2><button class="btn sm" (click)="load()">Refresh</button></div>
      <div class="list" *ngIf="rows.length; else empty"><div class="row" *ngFor="let r of rows"><div><div class="row-title">{{r.subject}} <span class="badge" [class.warn]="r.status==='open'" [class.ok]="r.status!=='open'">{{r.status}}</span></div><div class="row-sub">{{r.type}} · {{r.createdAtUtc | date:'short'}}<span *ngIf="r.details"> · {{r.details}}</span></div></div></div></div>
      <ng-template #empty><div class="empty">No issues.</div></ng-template>
    </div>
  </div>`
})
export class IssuesComponent implements OnInit {
  rows:any[]=[]; customers:any[]=[]; msg=''; err=''; busy=false; form:any={type:'complaint',clientId:'',subject:'',details:''};
  constructor(private api:SfaService, private sync:SfaSyncService){}
  ngOnInit(){ this.load(); this.api.myCustomers().subscribe({next:(r:any)=>this.customers=r||[],error:(e:any)=>{ this.err = e?.error?.error || e?.message || 'Failed to load customers.'; }}); }
  load(){ this.api.myIssues().subscribe({next:(r:any)=>this.rows=r||[],error:(e:any)=>{ this.err = e?.error?.error || e?.message || 'Failed to load issues.'; }}); }
  save(){ this.err=''; this.msg=''; if(!this.form.subject){this.err='Subject required.'; return;} const body = { ...this.form, clientId: this.form.clientId || null }; if(!navigator.onLine){ this.sync.enqueue({entityType:'issue',entityId:'iss-'+Date.now(),operationType:'create',payload:body}); this.msg='Offline: issue queued for sync.'; this.form.subject=''; this.form.details=''; return; } this.busy=true; this.api.createIssue(body).subscribe({ next:()=>{ this.msg='Issue submitted.'; this.form.subject=''; this.form.details=''; this.busy=false; this.load(); }, error:(e:any)=>{ if(!navigator.onLine||e?.status===0){ this.sync.enqueue({entityType:'issue',entityId:'iss-'+Date.now(),operationType:'create',payload:body}); this.msg='Offline: issue queued for sync.'; this.busy=false; } else { this.err=e?.error?.error||e?.message||'Failed.'; this.busy=false; } } }); }
}
