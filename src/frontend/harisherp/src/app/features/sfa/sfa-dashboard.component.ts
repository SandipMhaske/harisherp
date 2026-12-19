import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { KpiCardComponent } from '../../shared/components/kpi-card/kpi-card.component';

@Component({
  selector: 'app-sfa-dashboard',
  standalone: true,
  imports: [CommonModule, KpiCardComponent],
  templateUrl: './sfa-dashboard.component.html'
})
export class SfaDashboardComponent implements OnInit {
  team: any[] = [];
  leads: any[] = [];
  devices: any[] = [];
  message = '';
  error = '';

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.http.get<any[]>('/api/v1/sfa/manager/summary').subscribe({
      next: r => this.team = r ?? [],
      error: () => this.error = 'Could not load the sales team summary.'
    });
    this.http.get<any[]>('/api/v1/sfa/leads?status=submitted').subscribe({
      next: r => this.leads = r ?? [],
      error: (e: any) => this.error = e?.error?.error || 'Could not load pending leads.'
    });
    this.http.get<any[]>('/api/v1/sfa/devices').subscribe({
      next: r => this.devices = r ?? [],
      error: (e: any) => this.error = e?.error?.error || 'Could not load devices.'
    });
  }

  private sum(key: string): number {
    return this.team.reduce((s, r) => s + Number(r[key] ?? 0), 0);
  }

  get visitsToday(): number { return this.sum('visitsToday'); }
  get visitsCompleted(): number { return this.sum('visitsCompletedToday'); }
  get monthSalesLabel(): string { return this.money(this.sum('monthSales')); }
  get monthCollectionsLabel(): string { return this.money(this.sum('monthCollections')); }
  get outstandingLabel(): string { return this.money(this.sum('outstanding')); }

  money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  approve(lead: any): void {
    if (!confirm(`Approve ${lead.businessName}? This creates a customer record.`)) return;
    this.message = '';
    this.error = '';
    this.http.post(`/api/v1/sfa/leads/${lead.id}/approve`, {}).subscribe({
      next: () => { this.message = `${lead.businessName} approved and added as a customer.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not approve the lead.'
    });
  }

  reject(lead: any): void {
    const reason = prompt(`Reason for rejecting ${lead.businessName}?`);
    if (reason === null) return;
    this.message = '';
    this.error = '';
    this.http.post(`/api/v1/sfa/leads/${lead.id}/reject`, { reason }).subscribe({
      next: () => { this.message = `${lead.businessName} rejected.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not reject the lead.'
    });
  }

  revoke(device: any): void {
    if (!confirm(`Revoke device ${device.deviceName || device.deviceId}?`)) return;
    this.message = '';
    this.error = '';
    this.http.post(`/api/v1/sfa/devices/${device.id}/revoke`, {}).subscribe({
      next: () => { this.message = 'Device revoked.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not revoke the device.'
    });
  }
}
