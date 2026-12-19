import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpParams } from '@angular/common/http';

@Component({
  selector: 'app-upi',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './upi.component.html'
})
export class UpiComponent {
  upiId = ''; name = ''; amount = 0; note = ''; uri = ''; qrUrl = ''; error = '';
  constructor(private http: HttpClient) {}

  params(): HttpParams {
    let p = new HttpParams().set('upiId', this.upiId).set('amount', String(this.amount || 0));
    if (this.name) p = p.set('name', this.name);
    if (this.note) p = p.set('note', this.note);
    return p;
  }

  build(): void {
    this.error=''; this.uri=''; if (this.qrUrl) { URL.revokeObjectURL(this.qrUrl); this.qrUrl=''; }
    const upiId = this.upiId.trim();
    const amount = Number(this.amount || 0);
    if (!upiId) { this.error = 'UPI ID is required.'; return; }
    if (amount < 0) { this.error = 'Amount cannot be negative.'; return; }
    this.upiId = upiId;
    const p = this.params();
    this.http.get<any>('/api/upi/uri', { params: p }).subscribe({ next: r => this.uri = r?.uri ?? '', error: (e: any) => this.error = e?.error?.error || 'Invalid UPI ID / amount.' });
    this.http.get('/api/upi/qr', { params: p, responseType: 'blob' as const }).subscribe({ next: (blob: Blob) => this.qrUrl = URL.createObjectURL(blob), error: (e: any) => this.error = e?.error?.error || 'Could not render QR.' });
  }
}
