import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-client-credits',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './client-credits.component.html'
})
export class ClientCreditsComponent implements OnInit {
  clients: any[] = []; invoices: any[] = []; clientId=''; targetId=''; amount=0; credit: any = null; result: any = null; message=''; error=''; saving = false;
  constructor(private http: HttpClient) {}
  ngOnInit(): void {
    this.http.get<any>('/api/clients?page=1&pageSize=500').subscribe({ next: r => this.clients = r?.items ?? [], error: () => { this.error = 'Could not load clients.'; } });
    this.http.get<any>('/api/bills?page=1&pageSize=200').subscribe({ next: r => this.invoices = r?.items ?? [], error: () => { this.error = 'Could not load invoices.'; } });
  }
  loadCredit(): void {
    this.message=''; this.error='';
    if (!this.clientId) { this.credit = null; return; }
    this.http.get<any>(`/api/clients/${this.clientId}/credit`).subscribe({ next: r => this.credit=r, error: (e: any) => this.error = e?.error?.error || 'Could not load credit.' });
  }
  apply(): void {
    if (this.saving) return;
    this.message=''; this.error='';
    if (!this.clientId) { this.error='Select a client.'; return; }
    if (!this.targetId) { this.error='Select a target invoice.'; return; }
    if (!(Number(this.amount) > 0)) { this.error='Enter an amount greater than 0.'; return; }
    const amount = Number(this.amount);
    this.saving = true;
    this.http.post<any>(`/api/invoices/${this.targetId}/apply-credit`, { amount }).subscribe({
      next: r => { this.saving = false; this.result=r; this.message=`Applied ${r?.amountApplied ?? 0}.`; this.amount=0; this.loadCredit(); },
      error: (e: any) => { this.saving = false; this.error = typeof e?.error === 'string' ? e.error : (e?.error?.error || 'Could not apply credit.'); }
    });
  }
}
