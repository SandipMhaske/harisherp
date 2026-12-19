import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { KpiCardComponent } from '../../shared/components/kpi-card/kpi-card.component';
import { InventoryService } from './inventory.service';

function localIsoDate(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

@Component({
  selector: 'app-inventory',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './inventory.component.html'
})
export class InventoryComponent implements OnInit {
  godowns: any[] = [];
  branches: any[] = [];
  branchFilter = '';
  stock: any[] = [];
  moves: any[] = [];
  products: any[] = [];
  reorder: any[] = [];
  schemes: any[] = [];
  valuation: any = null;
  layers: any[] = [];
  layerProductName = '';
  schemeForm: any = null;
  search = '';
  godownFilter = '';
  message = '';
  error = '';

  newGodown = '';
  stockForm: any = null;
  showMove = false;
  saving = false;
  move: any = this.emptyMove();

  constructor(private svc: InventoryService, private http: HttpClient) {}

  ngOnInit(): void {
    this.load();
    this.svc.branches().subscribe({ next: (rows: any[]) => this.branches = rows, error: () => { this.error = 'Could not load branches.'; } });
    this.http.get<any>('/api/products?page=1&pageSize=500').subscribe({ next: (r: any) => this.products = r?.items ?? [], error: () => { this.error = 'Could not load products.'; } });
  }

  get bookValue(): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 })
      .format(Number(this.valuation?.totalBookValue || 0));
  }

  load(): void {
    const branch = this.branchFilter || undefined;
    this.svc.godowns(branch).subscribe({ next: (rows: any[]) => this.godowns = rows, error: () => this.error = 'Could not load godowns.' });
    this.svc.godownStock({ godownId: this.godownFilter || undefined, branchId: branch }).subscribe({ next: (rows: any[]) => this.stock = rows, error: () => { this.error = 'Could not load godown stock.'; } });
    this.svc.stockMoves(branch).subscribe({ next: (rows: any[]) => this.moves = rows, error: () => { this.error = 'Could not load stock moves.'; } });
    this.svc.reorderSuggestions().subscribe({ next: (rows: any[]) => this.reorder = rows, error: () => { this.error = 'Could not load reorder suggestions.'; } });
    this.http.get<any[]>('/api/inventory-ops/schemes').subscribe({ next: rows => this.schemes = rows, error: () => { this.error = 'Could not load schemes.'; } });
    this.http.get<any>('/api/inventory-ops/valuation').subscribe({ next: r => this.valuation = r, error: () => { this.error = 'Could not load valuation.'; } });
  }

  private emptyMove(): any {
    return { type: 'adjustment', productId: '', qty: 0, delta: 0, godown: '', fromGodown: '', toGodown: '', reason: '', note: '', date: localIsoDate(), branchId: this.branchFilter || '' };
  }

  productName(id: string): string {
    return this.products.find(p => p.id === id)?.name || id?.slice(0, 8) || '—';
  }

  godownName(id: string): string {
    return this.godowns.find(g => g.id === id)?.name || '—';
  }

  get filteredStock(): any[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.stock;
    return this.stock.filter(s => this.productName(s.productId).toLowerCase().includes(q));
  }

  addGodown(): void {
    const name = this.newGodown.trim();
    if (!name) { this.error = 'Godown name is required.'; return; }
    this.message = '';
    this.error = '';
    this.svc.createGodown({ name, branchId: this.branchFilter || null }).subscribe({
      next: () => { this.newGodown = ''; this.message = 'Godown added.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not add godown.'
    });
  }

  removeGodown(g: any): void {
    if (!confirm(`Delete godown "${g.name}"? Stock rows for it may block deletion.`)) return;
    this.message = '';
    this.error = '';
    this.svc.removeGodown(g.id).subscribe({
      next: () => { this.message = 'Godown deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete godown.'
    });
  }

  editStock(s?: any): void {
    this.stockForm = s
      ? { godownId: s.godownId, productId: s.productId, quantity: s.quantity, branchId: s.branchId || '' }
      : { godownId: this.godownFilter || '', productId: '', quantity: 0, branchId: this.branchFilter || '' };
  }

  saveStock(): void {
    if (!this.stockForm?.godownId || !this.stockForm?.productId) { this.error = 'Pick a godown and product.'; return; }
    const quantity = Number(this.stockForm.quantity || 0);
    if (quantity < 0 || Number.isNaN(quantity)) { this.error = 'Quantity cannot be negative.'; return; }
    this.message = '';
    this.error = '';
    this.svc.setGodownStock({
      godownId: this.stockForm.godownId,
      productId: this.stockForm.productId,
      quantity,
      branchId: this.stockForm.branchId || null
    }).subscribe({
      next: () => { this.stockForm = null; this.message = 'Godown stock saved.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not save stock.'
    });
  }

  openMove(): void {
    this.message = '';
    this.error = '';
    this.move = this.emptyMove();
    this.showMove = true;
  }

  createReorder(r: any): void {
    this.svc.createReorder(r.productId).subscribe({ next: () => { this.message = 'Draft PO created from reorder suggestion.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not create reorder PO.' });
  }

  reorderAll(): void {
    this.http.post<any>('/api/purchase-orders/reorder-all', {}).subscribe({ next: () => { this.message = 'Bulk draft PO created.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not create bulk reorder PO.' });
  }

  editScheme(s?: any): void {
    this.schemeForm = s
      ? { ...s, validFrom: s.validFrom?.slice(0, 10) || '', validTo: s.validTo?.slice(0, 10) || '' }
      : { id: '', name: '', schemeType: 'buy-x-get-y', productId: this.products[0]?.id || '', buyQty: 0, freeQty: 0, discountPercent: 0, validFrom: '', validTo: '', active: true };
  }

  saveScheme(): void {
    const name = String(this.schemeForm?.name ?? '').trim();
    if (!name) { this.error = 'Scheme name is required.'; return; }
    const buyQty = Number(this.schemeForm.buyQty || 0);
    const freeQty = Number(this.schemeForm.freeQty || 0);
    const discountPercent = Number(this.schemeForm.discountPercent || 0);
    if ([buyQty, freeQty, discountPercent].some(v => v < 0 || Number.isNaN(v))) { this.error = 'Scheme values cannot be negative.'; return; }
    if (this.schemeForm.validFrom && this.schemeForm.validTo && this.schemeForm.validFrom > this.schemeForm.validTo) { this.error = 'Valid from cannot be after valid to.'; return; }
    this.message = ''; this.error = '';
    const payload = {
      ...this.schemeForm,
      name,
      productId: this.schemeForm.productId || null,
      buyQty,
      freeQty,
      discountPercent,
      validFrom: this.schemeForm.validFrom || null,
      validTo: this.schemeForm.validTo || null
    };
    this.http.post<any>('/api/inventory-ops/schemes', payload).subscribe({
      next: () => { this.schemeForm = null; this.message = 'Scheme saved.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not save scheme.'
    });
  }

  removeScheme(s: any): void {
    if (!confirm(`Delete scheme "${s.name}"?`)) return;
    this.http.delete(`/api/inventory-ops/schemes/${s.id}`).subscribe({
      next: () => { this.message = 'Scheme deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete scheme.'
    });
  }

  showLayers(p: any): void {
    this.message = ''; this.error = '';
    this.layerProductName = p.name;
    this.http.get<any[]>(`/api/inventory-ops/layers?productId=${p.productId}`).subscribe({
      next: rows => this.layers = rows,
      error: (e: any) => this.error = e?.error?.error || 'Could not load cost layers.'
    });
  }

  saveMove(): void {
    if (!this.move.productId) { this.error = 'Pick a product.'; return; }
    const qty = Number(this.move.qty);
    if (!(qty > 0)) { this.error = 'Quantity must be greater than zero.'; return; }
    if (this.move.type === 'transfer' && (!this.move.fromGodown || !this.move.toGodown)) { this.error = 'A transfer needs both godowns.'; return; }
    if (this.move.type === 'transfer' && this.move.fromGodown === this.move.toGodown) { this.error = 'From and to godown must be different.'; return; }
    if (this.move.type === 'adjustment' && !this.move.godown) { this.error = 'Pick a godown for the adjustment.'; return; }
    this.message = '';
    this.error = '';
    this.saving = true;
    const signed = this.move.type === 'adjustment' ? qty * (Number(this.move.delta) < 0 ? -1 : 1) : 0;
    this.svc.createStockMove({
      productId: this.move.productId,
      branchId: this.move.branchId || null,
      type: this.move.type,
      fromGodown: this.move.type === 'transfer' ? this.move.fromGodown : null,
      toGodown: this.move.type === 'transfer' ? this.move.toGodown : null,
      godown: this.move.type === 'adjustment' ? this.move.godown || null : null,
      qty,
      delta: signed,
      reason: this.move.reason,
      note: this.move.note,
      date: this.move.date
    }).subscribe({
      next: () => { this.saving = false; this.showMove = false; this.message = 'Stock movement recorded.'; this.load(); },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not record movement.'; }
    });
  }
}
