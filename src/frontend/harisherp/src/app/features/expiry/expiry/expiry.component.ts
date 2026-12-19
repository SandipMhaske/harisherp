import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { ProductsService } from '../../products/products.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';
import { DEFAULT_EXPIRY_SETTINGS, ExpiryService, ExpirySettings } from '../expiry.service';

@Component({
  selector: 'app-expiry',
  standalone: true,
  imports: [FormsModule, KpiCardComponent],
  templateUrl: './expiry.component.html',
  styleUrl: './expiry.component.css'
})
export class ExpiryComponent implements OnInit {
  batches: any[] = [];
  products: any[] = [];
  settings: ExpirySettings = { ...DEFAULT_EXPIRY_SETTINGS };
  statusFilter = 'all';
  search = '';
  showSettings = false;
  message = '';
  readonly statuses = [
    ['all', 'All'], ['VALID', 'Valid'], ['EXPIRING_SOON', 'Expiring Soon'],
    ['EXPIRING_TODAY', 'Today'], ['EXPIRED', 'Expired'], ['BLOCKED', 'Blocked'],
    ['QUARANTINED', 'Quarantined'], ['DEPLETED', 'Depleted']
  ];

  constructor(private svc: ExpiryService, private productsSvc: ProductsService) {}

  ngOnInit(): void { this.load(); }

  load(): void {
    forkJoin({
      batches: this.svc.listBatches().pipe(catchError(() => of([]))),
      products: this.productsSvc.list(1, 500).pipe(catchError(() => of({ items: [] }))),
      settings: this.svc.getSettings()
    }).subscribe(({ batches, products, settings }) => {
      this.batches = batches || [];
      this.products = products?.items || [];
      this.settings = settings;
    });
  }

  private today(): string {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  private dayValue(value: unknown): string { return String(value ?? '').slice(0, 10); }

  daysLeft(expiry: unknown): number | null {
    const e = this.dayValue(expiry);
    const t = this.today();
    if (!/^\d{4}-\d{2}-\d{2}$/.test(e) || !/^\d{4}-\d{2}-\d{2}$/.test(t)) return null;
    return Math.round((Date.parse(`${e}T00:00:00Z`) - Date.parse(`${t}T00:00:00Z`)) / 86400000);
  }

  status(b: any): string {
    const qty = Number(b?.availableQty ?? 0);
    if (qty <= 0) return 'DEPLETED';
    if (b?.blocked) return 'BLOCKED';
    if (b?.quarantined) return 'QUARANTINED';
    const exp = this.dayValue(b?.expiryDate);
    if (!exp) return 'VALID';
    const left = this.daysLeft(exp);
    if (left === null) return 'VALID';
    if (left < 0) return 'EXPIRED';
    if (left === 0) return 'EXPIRING_TODAY';
    return left <= Math.max(0, Number(this.settings.warningDays) || 0) ? 'EXPIRING_SOON' : 'VALID';
  }

  label(status: string): string {
    return ({
      VALID: 'Valid', EXPIRING_SOON: 'Expiring Soon', EXPIRING_TODAY: 'Expires Today',
      EXPIRED: 'Expired', BLOCKED: 'Blocked', QUARANTINED: 'Quarantined', DEPLETED: 'Depleted'
    } as Record<string, string>)[status] || status;
  }

  get summary(): { total: number; expiring: number; expired: number; blocked: number; atRisk: number } {
    const rows = this.rows();
    return {
      total: rows.length,
      expiring: rows.filter(r => r.status === 'EXPIRING_SOON' || r.status === 'EXPIRING_TODAY').length,
      expired: rows.filter(r => r.status === 'EXPIRED').length,
      blocked: rows.filter(r => r.status === 'BLOCKED').length,
      atRisk: rows.filter(r => r.status === 'EXPIRED' || r.status === 'EXPIRING_SOON' || r.status === 'EXPIRING_TODAY')
        .reduce((sum, r) => sum + Number(r.costValue || 0), 0)
    };
  }

  rows(): any[] {
    const q = this.search.trim().toLowerCase();
    const products = new Map(this.products.map(p => [p.id, p]));
    return this.batches.map((b: any) => {
      const product: any = products.get(b.productId);
      const qty = Math.max(0, Number(b.availableQty ?? 0));
      const rate = Number(b.purchaseRate ?? product?.purchasePrice ?? 0) || 0;
      return {
        ...b,
        productName: product?.name || '—',
        days: b.expiryDate ? this.daysLeft(b.expiryDate) : null,
        status: this.status(b),
        qty,
        costValue: qty * rate
      };
    }).filter((r: any) => (this.statusFilter === 'all' || r.status === this.statusFilter)
      && (!q || r.productName.toLowerCase().includes(q) || String(r.batchNumber ?? '').toLowerCase().includes(q) || String(r.supplierName ?? '').toLowerCase().includes(q)))
      .sort((a: any, b: any) => this.dayValue(a.expiryDate || '9999').localeCompare(this.dayValue(b.expiryDate || '9999')));
  }

  money(n: number): string { return `₹${(Number(n) || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`; }

  toggleBlock(b: any): void {
    const action = b.blocked ? 'unblock' : 'block';
    if (!b.blocked && !confirm(`Block batch ${b.batchNumber || ''} from sale allocation?`)) return;
    this.svc.batchAction(b.id, action).subscribe({
      next: () => { this.message = action === 'block' ? 'Batch blocked' : 'Batch unblocked'; this.load(); },
      error: e => this.message = e?.error?.error || `Failed to ${action} batch`
    });
  }

  quantityAction(b: any, action: 'write-off' | 'damage' | 'supplier-return'): void {
    const avail = Math.max(0, Number(b.availableQty ?? 0));
    const answer = prompt(`Available: ${avail}. Quantity to ${action}:`, String(avail));
    if (answer === null || answer === '') return;
    const qty = Number(answer);
    if (!(qty > 0) || qty > avail + 1e-9) { this.message = `Quantity must be between 0 and ${avail}`; return; }
    const reason = prompt('Reason (recorded for audit):', action === 'supplier-return' ? 'Near expiry' : 'Expired') ?? '';
    this.svc.batchAction(b.id, action, qty, reason).subscribe({
      next: () => { this.message = `Batch ${action} recorded`; this.load(); },
      error: e => this.message = e?.error?.error || `Failed to ${action} batch`
    });
  }

  deleteEmpty(b: any): void {
    if (Number(b.availableQty ?? 0) > 0 || !confirm(`Delete empty batch ${b.batchNumber || ''}?`)) return;
    this.svc.deleteBatch(b.id).subscribe({
      next: () => { this.message = 'Batch deleted'; this.load(); },
      error: e => this.message = e?.error?.error || 'Failed to delete batch'
    });
  }

  saveSettings(): void {
    const saved: ExpirySettings = {
      ...this.settings,
      warningDays: Number(this.settings.warningDays) || 30,
      minSaleableDays: Number(this.settings.minSaleableDays) || 0,
      blockExpiredSales: this.settings.blockExpiredSales !== false,
      fefoEnabled: this.settings.fefoEnabled !== false
    };
    this.svc.saveSettings(saved).subscribe({
      next: () => { this.settings = saved; this.showSettings = false; this.message = 'Expiry settings saved'; },
      error: () => this.message = 'Failed to save settings'
    });
  }
}
