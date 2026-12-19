import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SfaService } from '../salesman/sfa.service';
import { SfaSyncService } from '../sfa-sync.service';

@Component({
  selector: 'app-expenses', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>Expenses</h1><p>Submit field expenses. Posted to ERP expenses.</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="card">
      <div class="form-grid">
        <div class="field"><label>Date</label><input type="date" [(ngModel)]="form.date" /></div>
        <div class="field"><label>Category</label><input [(ngModel)]="form.category" placeholder="Travel / Food / Other" /></div>
        <div class="field"><label>Amount *</label><input type="number" min="0" step="0.01" [(ngModel)]="form.amount" /></div>
        <div class="field"><label>Payment mode</label><select [(ngModel)]="form.paymentMode"><option>Cash</option><option>UPI</option><option>Bank</option></select></div>
        <div class="field span2"><label>Description</label><input [(ngModel)]="form.description" placeholder="What was this expense for?" /></div>
        <div class="field span2"><label>Note</label><textarea [(ngModel)]="form.note"></textarea></div>
      </div>
      <div class="actions"><button class="btn primary" (click)="save()" [disabled]="busy || !(form.amount>0)">{{busy?'Saving...':'Submit expense'}}</button></div>
      <p class="muted" style="margin:12px 0 0;font-size:12px">Offline: expense is queued and synced later.</p>
    </div>
    <div class="card"><div class="card-head"><h2>My expenses</h2><button class="btn sm" (click)="load()">Refresh</button></div>
      <div class="list" *ngIf="rows.length; else empty"><div class="row" *ngFor="let r of rows"><div><div class="row-title">{{r.description || r.category || 'Expense'}} · ₹{{r.amount | number:'1.2-2'}}</div><div class="row-sub">{{r.date | date:'mediumDate'}} · {{r.category}} · {{r.paymentMode}}</div></div></div></div>
      <ng-template #empty><div class="empty">{{loading ? 'Loading expenses...' : 'No expenses found.'}}</div></ng-template>
    </div>
  </div>`
})
export class ExpensesComponent implements OnInit {
  rows: any[] = []; msg=''; err=''; busy=false; loading=true;
  form: any = { date: new Date().toISOString().slice(0,10), category:'Field', amount:null, paymentMode:'Cash', description:'', note:'' };
  constructor(private api: SfaService, private sync: SfaSyncService) {}
  ngOnInit() { this.load(); }
  load() { this.loading = true; this.api.myExpenses().subscribe({ next: (r: any) => { this.rows = r || []; this.loading = false; }, error: (e:any) => { this.err = e?.error?.error || e?.message || 'Failed to load expenses.'; this.loading = false; } }); }
  save() {
    this.err=''; this.msg=''; if (!(Number(this.form.amount) > 0)) { this.err='Enter amount.'; return; }
    const body = { ...this.form, amount: Number(this.form.amount), date: this.form.date ? new Date(this.form.date).toISOString() : null };
    if (!navigator.onLine) { this.sync.enqueue({ entityType: 'expense', entityId: 'exp-' + Date.now(), operationType: 'create', payload: body }); this.msg='Offline: expense queued for sync.'; this.form.amount=null; this.form.description=''; this.form.note=''; return; }
    this.busy=true;
    this.api.createExpense(body).subscribe({
      next: () => { this.msg='Expense submitted.'; this.form.amount=null; this.form.description=''; this.form.note=''; this.busy=false; this.load(); },
      error: (e: any) => { if (!navigator.onLine || e?.status === 0) { this.sync.enqueue({ entityType: 'expense', entityId: 'exp-' + Date.now(), operationType: 'create', payload: body }); this.msg='Offline: expense queued for sync.'; this.busy=false; } else { this.err = e?.error?.error || e?.message || 'Failed.'; this.busy=false; } }
    });
  }
}
