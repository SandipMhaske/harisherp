import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-maintenance',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './maintenance.component.html'
})
export class MaintenanceComponent {
  stockResult: any = null; paymentsResult: any = null; message = ''; error = ''; apply = false;
  constructor(private http: HttpClient) {}

  reconcileStock(): void {
    this.message=''; this.error='';
    this.http.post<any>(`/api/reconcile-stock?apply=${this.apply}`, {}).subscribe({ next: r => { this.stockResult=r; this.message=`Reconcile stock: ${r?.changed ?? 0} changed.`; }, error: (e: any) => this.error = e?.error?.error || 'Failed.' });
  }

  reconcilePayments(): void {
    this.message=''; this.error='';
    this.http.post<any>('/api/reconcile-bill-payments', {}).subscribe({ next: r => { this.paymentsResult=r; this.message=`Reconciled ${r?.reconciled ?? 0} invoices.`; }, error: (e: any) => this.error = e?.error?.error || 'Failed.' });
  }

  export(): void {
    this.message=''; this.error='';
    this.http.get('/api/export', { responseType: 'blob' as const }).subscribe({
      next: (blob: Blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url; a.download = `harisherp-export-${new Date().toISOString().slice(0,10)}.json`;
        a.click(); URL.revokeObjectURL(url);
        this.message = 'Export downloaded.';
      },
      error: (e: any) => this.error = e?.error?.error || 'Could not export.'
    });
  }
}
