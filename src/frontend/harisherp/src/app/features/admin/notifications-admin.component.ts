import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { KpiCardComponent } from '../../shared/components/kpi-card/kpi-card.component';

@Component({
  selector: 'app-notifications-admin',
  standalone: true,
  imports: [CommonModule, FormsModule, KpiCardComponent],
  templateUrl: './notifications-admin.component.html'
})
export class NotificationsAdminComponent implements OnInit {
  alerts: any[] = []; subscriptions: any[] = []; vapidKey = ''; message = ''; error = ''; ntfyConfigured = false;
  endpoint = ''; p256dh = ''; auth = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); }
  load(): void {
    this.http.get<any[]>('/api/notifications').subscribe({ next: r => this.alerts = r, error: () => this.error = 'Could not load alerts.' });
    this.http.get<any[]>('/api/notifications/subscriptions').subscribe({ next: r => this.subscriptions = r, error: () => { this.error = 'Could not load push subscriptions.'; } });
    this.http.get<any>('/api/notifications/vapid-public-key').subscribe({ next: r => this.vapidKey = r?.publicKey ?? '', error: () => { this.error = 'Could not load push key.'; } });
    this.http.get<any>('/api/notifications/ntfy-status').subscribe({ next: r => this.ntfyConfigured = !!r?.configured, error: () => { this.ntfyConfigured = false; } });
  }
  run(): void { this.message=''; this.error=''; this.http.post<any>('/api/notifications/run', {}).subscribe({ next: r => { this.message=`Ran rules: ${r?.created?.length ?? 0} created.`; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not run (Owner/Admin required).' }); }
  test(): void { this.message=''; this.error=''; this.http.post<any>('/api/notifications/test', {}).subscribe({ next: r => this.message=`Test sent: ${r?.sent ?? 0}.`, error: (e: any) => this.error = e?.error?.error || 'Push not configured.' }); }
  register(): void { this.message=''; this.error=''; this.http.post<any>('/api/notifications/subscriptions', { endpoint: this.endpoint, keys: { p256dh: this.p256dh, auth: this.auth } }).subscribe({ next: () => { this.message='Registered.'; this.endpoint=''; this.p256dh=''; this.auth=''; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not register.' }); }
  remove(id: string): void { if (!confirm('Remove this push subscription?')) return; this.http.delete(`/api/notifications/subscriptions/${id}`).subscribe({ next: () => { this.message='Removed.'; this.load(); }, error: () => this.error='Could not remove.' }); }
}
