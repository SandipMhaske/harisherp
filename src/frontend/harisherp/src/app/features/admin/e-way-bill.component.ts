import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-e-way-bill',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './e-way-bill.component.html'
})
export class EWayBillComponent implements OnInit {
  invoices: any[] = [];
  invoiceId = '';
  invoice: any = null;
  error = '';
  message = '';
  extendDays = 1;
  cancelReason = '';
  transport: any = this.emptyTransport();

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<any>('/api/bills?page=1&pageSize=100').subscribe({ next: r => this.invoices = r?.items ?? [], error: () => { this.error = 'Could not load invoices.'; } });
  }

  private emptyTransport(): any {
    return { transporterName: '', transporterId: '', vehicleNo: '', vehicleType: 'Regular', distanceKm: 0, fromPlace: '', toPlace: '', notes: '' };
  }

  load(): void {
    if (!this.invoiceId) return;
    this.error = ''; this.message = '';
    this.http.get<any>(`/api/bills/${this.invoiceId}`).subscribe({ next: d => this.invoice = d, error: (e: any) => this.error = e?.error?.error || 'Could not load invoice.' });
  }

  private requireInvoice(): boolean { if (!this.invoiceId) { this.error = 'Select an invoice first.'; return false; } return true; }

  generateEInvoice(): void {
    if (!this.requireInvoice()) return;
    this.post(`/api/einvoice/${this.invoiceId}/generate`, {}, 'Local e-invoice reference saved. Not filed with the IRP.');
  }

  cancelEInvoice(): void {
    if (!this.requireInvoice()) return;
    if (!this.cancelReason.trim()) { this.error = 'Cancel reason is required.'; return; }
    this.post(`/api/einvoice/${this.invoiceId}/cancel`, { reason: this.cancelReason.trim() }, 'E-invoice cancelled.');
  }

  generateEway(): void {
    if (!this.requireInvoice()) return;
    this.post(`/api/eway-bills/${this.invoiceId}/generate`, {}, 'Local e-way reference saved. Not filed with NIC.');
  }

  extendEway(): void {
    if (!this.requireInvoice()) return;
    const days = Number(this.extendDays || 0);
    if (!(days > 0)) { this.error = 'Enter extension days greater than 0.'; return; }
    this.post(`/api/eway-bills/${this.invoiceId}/extend`, { days }, 'E-way bill extended.');
  }

  cancelEway(): void {
    if (!this.requireInvoice()) return;
    if (!this.cancelReason.trim()) { this.error = 'Cancel reason is required.'; return; }
    this.post(`/api/eway-bills/${this.invoiceId}/cancel`, { reason: this.cancelReason.trim() }, 'E-way bill cancelled.');
  }

  saveTransport(): void {
    if (!this.requireInvoice()) return;
    const distanceKm = Number(this.transport.distanceKm || 0);
    if (distanceKm < 0) { this.error = 'Distance cannot be negative.'; return; }
    this.post(`/api/eway-bills/${this.invoiceId}/transport`, { payloadJson: JSON.stringify({ ...this.transport, distanceKm }) }, 'Transport details saved.');
  }

  private post(url: string, body: any, ok: string): void {
    this.message = ''; this.error = '';
    this.http.post<any>(url, body).subscribe({
      next: () => { this.message = ok; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Action failed.'
    });
  }
}
