import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-self',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './self.component.html'
})
export class SelfComponent implements OnInit {
  data: any = null; error=''; message='';
  leaveTypes: any[] = [];
  form = { leaveTypeId: '', fromDate: '', toDate: '', reason: '' };

  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); this.http.get<any[]>('/api/leave-types').subscribe({ next: r => this.leaveTypes = r, error: () => { this.error = 'Could not load leave types.'; } }); }
  load(): void { this.http.get<any>('/api/self').subscribe({ next: r => this.data=r, error: (e: any) => this.error = e?.error?.error || 'Not linked to an employee.' }); }
  apply(): void {
    this.message=''; this.error='';
    if (!this.form.leaveTypeId) { this.error='Select a leave type.'; return; }
    if (!this.form.fromDate || !this.form.toDate) { this.error='From and to dates are required.'; return; }
    if (this.form.fromDate > this.form.toDate) { this.error='From date cannot be after to date.'; return; }
    this.http.post<any>('/api/self/leave', { ...this.form, reason: String(this.form.reason ?? '').trim(), status: 'pending' }).subscribe({ next: () => { this.message='Leave applied.'; this.form={leaveTypeId:'',fromDate:'',toDate:'',reason:''}; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not apply for leave.' });
  }
}
