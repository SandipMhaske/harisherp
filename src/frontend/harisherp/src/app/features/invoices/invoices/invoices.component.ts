import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ClientsService } from '../../clients/clients.service';
import { whatsappUrl } from '../../../core/share/whatsapp';
import { InvoicesService } from '../invoices.service';

@Component({
  selector: 'app-invoices',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './invoices.component.html'
})
export class InvoicesComponent implements OnInit {
  rows: any[] = [];
  totalCount = 0;
  page = 1;
  pageSize = 50;
  search = '';
  statusFilter = 'all';
  message = '';
  error = '';
  openingId = '';

  private readonly destroyRef = inject(DestroyRef);
  private searchTimer?: ReturnType<typeof setTimeout>;
  private phoneByClient = new Map<string, string>();
  private phonesLoaded = false;

  constructor(private svc: InvoicesService, private clients: ClientsService,
              private router: Router, private route: ActivatedRoute) {}

  ngOnInit(): void {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.search = params.get('search') ?? '';
      this.statusFilter = params.get('status') ?? 'all';
      this.page = 1;
      this.load();
    });
  }

  load(): void {
    this.svc.list(this.page, this.pageSize, { search: this.search, status: this.statusFilter }).subscribe({
      next: r => {
        this.rows = r?.items ?? [];
        this.totalCount = r?.totalCount ?? this.rows.length;
        this.loadPhones();
      },
      error: () => this.error = 'Could not load invoices.'
    });
  }

  private loadPhones(): void {
    if (this.phonesLoaded) return;
    this.phonesLoaded = true;
    this.clients.list(1, 500).then(res => {
      this.phoneByClient = new Map((res?.items ?? []).map((c: any) => [c.id, c.phone || '']));
    }).catch(() => { /* reminder opens without a phone */ });
  }

  onSearchChange(value: string): void {
    this.search = value;
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.applyFilters(), 300);
  }

  onStatusChange(): void {
    this.applyFilters();
  }

  private applyFilters(): void {
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        search: this.search.trim() || null,
        status: this.statusFilter === 'all' ? null : this.statusFilter
      },
      replaceUrl: true
    });
  }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.rows;
    return this.rows.filter(i =>
      [i.invoiceNumber, i.invoiceType, i.clientName, i.paymentStatus, i.invoiceDate]
        .some(v => String(v ?? '').toLowerCase().includes(q)));
  }

  get totalPages(): number { return Math.max(1, Math.ceil(this.totalCount / this.pageSize)); }

  go(delta: number): void {
    const next = this.page + delta;
    if (next < 1 || next > this.totalPages) return;
    this.page = next;
    this.load();
  }

  open(row: any): void {
    this.openingId = row.id;
    this.svc.get(row.id).subscribe({
      next: inv => { this.openingId = ''; this.router.navigate(['/invoices/print'], { state: { invoice: inv }, queryParams: { id: row.id } }); },
      error: e => { this.openingId = ''; this.error = e?.error?.error || 'Could not open invoice.'; }
    });
  }

  remove(row: any): void {
    if (!confirm(`Delete ${row.invoiceNumber}? It moves to the trash bin and can be restored from Settings.`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(row.id).subscribe({
      next: () => { this.message = `${row.invoiceNumber} moved to trash.`; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete invoice.'
    });
  }

  remind(row: any): void {
    const amount = new Intl.NumberFormat('en-IN', {
      style: 'currency', currency: row.currency || 'INR', maximumFractionDigits: 2
    }).format(Number(row.total || 0));
    const text = `Dear ${row.clientName || 'Customer'}, invoice ${row.invoiceNumber} dated ` +
      `${String(row.invoiceDate).slice(0, 10)} for ${amount} is ${row.paymentStatus || 'unpaid'}. ` +
      `Kindly arrange payment.`;
    const open = (phone: string) => {
      window.open(whatsappUrl(phone, text), '_blank', 'noopener');
    };
    open(this.phoneByClient.get(row.clientId) ?? '');
  }

  statusClass(status: string): string {
    if (status === 'paid') return 'ok';
    if (status === 'partial') return 'warn';
    if (status === 'unpaid') return 'bad';
    return 'info';
  }

  typeLabel(type: string): string {
    switch (type) {
      case 'credit-note': return 'Credit note';
      case 'proforma': return 'Proforma';
      case 'bill-of-supply': return 'Bill of supply';
      case 'composition': return 'Composition';
      case 'delivery-challan': return 'Delivery challan';
      default: return 'Tax invoice';
    }
  }
}
