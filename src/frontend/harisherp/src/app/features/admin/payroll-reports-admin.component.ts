import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpParams } from '@angular/common/http';

@Component({
  selector: 'app-payroll-reports-admin',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './payroll-reports-admin.component.html'
})
export class PayrollReportsAdminComponent implements OnInit {
  tab: 'register'|'departments'|'summary'|'payments'|'audit'|'statutory' = 'register';
  data: any = null; error='';
  from=''; to=''; year = new Date().getFullYear(); month=''; resource='';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); }

  setTab(t: any): void { this.tab=t; this.load(); }

  load(): void {
    this.error=''; let params = new HttpParams();
    if (this.tab === 'register' || this.tab === 'departments') { if (this.from) params=params.set('from', this.from); if (this.to) params=params.set('to', this.to); }
    if (this.tab === 'summary') params=params.set('year', String(this.year));
    if (this.tab === 'payments' && this.month) params=params.set('month', this.month);
    if (this.tab === 'statutory') params=params.set('month', this.month);
    if (this.tab === 'audit') { if (this.from) params=params.set('from', this.from); if (this.to) params=params.set('to', this.to); if (this.resource) params=params.set('resource', this.resource); }
    this.http.get<any>(`/api/payroll-reports/${this.tab}`, { params }).subscribe({ next: r => this.data=r, error: (e: any) => this.error = e?.error?.error || 'Could not load payroll report.' });
  }
}
