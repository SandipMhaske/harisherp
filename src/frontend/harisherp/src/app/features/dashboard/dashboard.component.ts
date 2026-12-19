import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { AuthService } from '../../core/auth/auth.service';
import { SignalrService } from '../../core/realtime/signalr.service';

interface DashboardAction {
  label: string;
  hint: string;
  route: string;
}

interface DashboardActionGroup {
  title: string;
  items: DashboardAction[];
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent implements OnInit {
  data: any = null;
  recent: any[] = [];
  trend: { date: string; total: number }[] = [];
  alerts: any = { expired: [], expiring: [] };
  error = '';
  lastUpdated = new Date();
  today = new Date();

  readonly actionGroups: DashboardActionGroup[] = [
    {
      title: 'Bill & collect',
      items: [
        { label: 'New invoice', hint: 'Create a GST invoice', route: '/invoices/new' },
        { label: 'Credit note', hint: 'Adjust a billed invoice', route: '/invoices/new?type=credit-note' },
        { label: 'Receipt', hint: 'Record a customer payment', route: '/receipts' },
        { label: 'Return order', hint: 'Take goods back', route: '/returns' }
      ]
    },
    {
      title: 'Buy & stock',
      items: [
        { label: 'Purchase', hint: 'Record a supplier bill', route: '/purchases' },
        { label: 'Purchase order', hint: 'Order and receive stock', route: '/purchase-orders' },
        { label: 'Delivery', hint: 'Dispatch to a customer', route: '/deliveries' },
        { label: 'Inventory', hint: 'Godowns, transfers, adjustments', route: '/inventory' }
      ]
    },
    {
      title: 'Books & compliance',
      items: [
        { label: 'Accounting', hint: 'Journal, trial balance, P&L', route: '/accounting' },
        { label: 'GST / ITR', hint: 'Returns, 2B match, e-way', route: '/compliance' },
        { label: 'Reports', hint: 'Sales, tax, HR and payroll', route: '/reports' },
        { label: 'Expenses', hint: 'Record business spend', route: '/expenses' }
      ]
    },
    {
      title: 'Operations',
      items: [
        { label: 'CRM & projects', hint: 'Leads, tasks, timesheets', route: '/crm' },
        { label: 'Manufacturing', hint: 'BOMs, work orders, subcontracts', route: '/manufacturing' },
        { label: 'HR', hint: 'People, attendance, leave', route: '/hr' },
        { label: 'Payroll', hint: 'Runs, payslips, statutory', route: '/payroll' }
      ]
    }
  ];

  constructor(private http: HttpClient, public auth: AuthService, private signalr: SignalrService) {}

  get greeting(): string {
    const hour = new Date().getHours();
    const part = hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening';
    const name = this.auth.userName;
    return name && name !== 'Signed in' ? `${part}, ${name}` : part;
  }

  get outstanding(): number {
    return Math.max(0, Number(this.data?.totalSales ?? 0) - Number(this.data?.receiptTotal ?? 0));
  }

  get collectionRate(): number {
    const billed = Number(this.data?.totalSales ?? 0);
    if (!billed) return 0;
    return Math.round((Number(this.data?.receiptTotal ?? 0) / billed) * 100);
  }

  get hasActivity(): boolean {
    return Number(this.data?.invoiceCount ?? 0) > 0;
  }

  ngOnInit(): void {
    this.load();
    this.signalr.start();
    this.signalr.joinDesk();
    this.signalr.on('invoiceCreated', () => this.load());
    this.signalr.on('receiptCreated', () => this.load());
    this.signalr.on('expenseCreated', () => this.load());
    this.signalr.on('entityChanged', () => this.load());
  }

  load(): void {
    this.http.get<any>('/api/reports/dashboard').subscribe({
      next: d => { this.data = d; this.error = ''; this.lastUpdated = new Date(); },
      error: () => this.error = 'Could not load dashboard figures.'
    });
    this.http.get<any>('/api/expiry/alerts').subscribe({
      next: a => this.alerts = { expired: a?.expired || [], expiring: a?.expiring || [] },
      error: () => { this.error = 'Could not load expiry alerts.'; }
    });
    this.http.get<any>('/api/bills?page=1&pageSize=6').subscribe({
      next: r => this.recent = r?.items ?? [],
      error: () => { this.error = 'Could not load recent invoices.'; }
    });
    this.loadTrend();
  }

  private loadTrend(): void {
    const day = 86400000;
    const today = new Date();
    const start = new Date(today.getTime() - 29 * day);
    const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    this.http.get<any[]>(`/api/reports/sales-summary?from=${iso(start)}&to=${iso(today)}`).subscribe({
      next: rows => {
        const byDate = new Map((rows ?? []).map(r => [String(r.date).slice(0, 10), Number(r.total ?? 0)]));
        this.trend = Array.from({ length: 30 }, (_, i) => {
          const date = iso(new Date(start.getTime() + i * day));
          return { date, total: byDate.get(date) ?? 0 };
        });
      },
      error: () => { this.error = 'Could not load sales trend.'; }
    });
  }

  get trendTotal(): number { return this.trend.reduce((s, d) => s + d.total, 0); }

  get trendPeak(): number { return Math.max(0, ...this.trend.map(d => d.total)); }

  barHeight(value: number): string {
    const peak = this.trendPeak;
    return peak > 0 ? Math.max(2, Math.round((value / peak) * 100)) + '%' : '2%';
  }

  statusClass(status: string): string {
    if (status === 'paid') return 'ok';
    if (status === 'unpaid') return 'bad';
    if (status === 'partial' || status === 'open') return 'warn';
    return 'info';
  }

  get alertCount(): number { return (this.alerts?.expired?.length || 0) + (this.alerts?.expiring?.length || 0); }
}
