import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-meta',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './meta.component.html'
})
export class MetaComponent {
  key = ''; value = ''; result: any = null; error = ''; message = '';
  readonly counters = ['counter_INV','counter_EST','counter_CN','counter_BOS','counter_COMP','counter_DC','counter_PO','counter_SO','counter_RT','counter_RCP'];
  readonly knownKeys = ['invoiceNumberSettings','googleDriveEnabled','googleDriveClientId','googleDriveFolder','expirySettings','salesman_config','googleDrive','custom'];
  constructor(private http: HttpClient) {}

  get(): void { const key = this.key.trim(); if (!key) { this.error='Key is required.'; return; } this.result=null; this.error=''; this.http.get<any>(`/api/meta/${encodeURIComponent(key)}`).subscribe({ next: r => { this.result=r; this.value=r?.value ?? ''; }, error: (e: any) => this.error = e?.error?.error || 'Could not read.' }); }
  set(): void { const key = this.key.trim(); if (!key) { this.error='Key is required.'; return; } this.error=''; this.message=''; this.http.post<any>(`/api/meta/${encodeURIComponent(key)}`, { value: this.value }).subscribe({ next: r => { this.result=r; this.message='Saved.'; }, error: (e: any) => this.error = e?.error?.error || 'Could not save.' }); }
  increment(): void { const key = this.key.trim(); if (!key) { this.error='Key is required.'; return; } this.error=''; this.message=''; this.http.post<any>(`/api/meta/${encodeURIComponent(key)}/increment`, {}).subscribe({ next: r => { this.result=r; this.message='Incremented.'; }, error: (e: any) => this.error = e?.error?.error || 'Could not increment.' }); }
}
