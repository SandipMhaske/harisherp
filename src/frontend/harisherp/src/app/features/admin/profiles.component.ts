import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-profiles',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './profiles.component.html'
})
export class ProfilesComponent implements OnInit {
  rows: any[] = []; form: any = this.empty(); message = ''; error = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); }
  private empty(): any { return { businessName: '', address: '', city: '', pin: '', state: '', country: 'India', gstin: '', pan: '', email: '', phone: '', bankName: '', accountNumber: '', ifsc: '', upiId: '' }; }
  load(): void { this.http.get<any[]>('/api/profiles').subscribe({ next: r => this.rows = r, error: () => this.error = 'Could not load.' }); }
  create(): void {
    this.message=''; this.error='';
    const businessName = String(this.form.businessName ?? '').trim();
    if (!businessName) { this.error = 'Business name is required.'; return; }
    this.http.post<any>('/api/profiles', { ...this.form, businessName }).subscribe({ next: () => { this.form = this.empty(); this.message='Added.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not add profile.' });
  }
  remove(p: any): void { if (!confirm(`Delete ${p.businessName}?`)) return; this.http.delete(`/api/profiles/${p.id}`).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: () => this.error='Could not delete.' }); }
}
