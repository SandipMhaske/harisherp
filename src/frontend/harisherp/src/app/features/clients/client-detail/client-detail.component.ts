import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

@Component({
  selector: 'app-client-detail',
  standalone: true,
  imports: [CommonModule, RouterLink, KpiCardComponent],
  templateUrl: './client-detail.component.html'
})
export class ClientDetailComponent implements OnInit {
  client: any = null;
  invoices: any[] = [];
  orders: any[] = [];
  receipts: any[] = [];
  tab = 'overview';
  loading = true;
  error = '';

  readonly tabs = [
    { key: 'overview', label: 'Overview' },
    { key: 'invoices', label: 'Invoices' },
    { key: 'orders', label: 'Orders' },
    { key: 'payments', label: 'Payments' }
  ];

  constructor(private http: HttpClient, private route: ActivatedRoute) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) { this.error = 'Customer not found.'; this.loading = false; return; }
    this.http.get<any>(`/api/clients/${id}`).subscribe({
      next: c => { this.client = c; this.loadActivity(c); },
      error: () => { this.error = 'Could not load this customer.'; this.loading = false; }
    });
  }

  private loadActivity(client: any): void {
    const name = String(client?.name ?? '').trim();
    forkJoin({
      invoices: this.http.get<any>(`/api/bills?page=1&pageSize=100&clientId=${client.id}`).pipe(catchError(() => of(null))),
      orders: this.http.get<any>(`/api/orders?page=1&pageSize=100&clientId=${client.id}`).pipe(catchError(() => of(null))),
      receipts: this.http.get<any>(`/api/receipts?page=1&pageSize=100&clientName=${encodeURIComponent(name)}`).pipe(catchError(() => of(null)))
    }).subscribe(({ invoices, orders, receipts }) => {
      this.invoices = invoices?.items ?? [];
      this.orders = orders?.items ?? [];
      this.receipts = receipts?.items ?? [];
      this.loading = false;
    });
  }

  money(value: number): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(value);
  }

  get totalSales(): number {
    return this.invoices.filter(i => i.invoiceType !== 'credit-note').reduce((s, i) => s + Number(i.total ?? 0), 0);
  }

  get outstanding(): number {
    return this.invoices.filter(i => i.invoiceType !== 'credit-note')
      .reduce((s, i) => s + Math.max(0, Number(i.total ?? 0) - Number(i.paidAmount ?? 0)), 0);
  }

  get receiptsTotal(): number {
    return this.receipts.reduce((s, r) => s + Number(r.amount ?? 0), 0);
  }

  get lastOrderDate(): string | null {
    const dates = this.orders.map(o => o.orderDate).filter(Boolean).sort().reverse();
    return dates[0] ?? null;
  }

  get creditUtilization(): number | null {
    const limit = Number(this.client?.creditLimit ?? 0);
    if (!limit) return null;
    return Math.min(100, Math.round(this.outstanding / limit * 100));
  }

  get aging(): { label: string; amount: number }[] {
    const now = Date.now();
    const buckets = [
      { label: 'Not due', amount: 0 },
      { label: '1–30 days', amount: 0 },
      { label: '31–60 days', amount: 0 },
      { label: '61–90 days', amount: 0 },
      { label: '90+ days', amount: 0 }
    ];
    for (const i of this.invoices) {
      if (i.invoiceType === 'credit-note') continue;
      const balance = Number(i.total ?? 0) - Number(i.paidAmount ?? 0);
      if (balance <= 0) continue;
      if (!i.dueDate) { buckets[0].amount += balance; continue; }
      const days = Math.floor((now - new Date(i.dueDate).getTime()) / 86400000);
      if (days <= 0) buckets[0].amount += balance;
      else if (days <= 30) buckets[1].amount += balance;
      else if (days <= 60) buckets[2].amount += balance;
      else if (days <= 90) buckets[3].amount += balance;
      else buckets[4].amount += balance;
    }
    return buckets;
  }

  statusClass(status: string): string {
    if (status === 'paid' || status === 'converted' || status === 'delivered') return 'ok';
    if (status === 'partial' || status === 'open' || status === 'confirmed') return 'warn';
    if (status === 'unpaid' || status === 'cancelled' || status === 'failed') return 'bad';
    return 'info';
  }
}
