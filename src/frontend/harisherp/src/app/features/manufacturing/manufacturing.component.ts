import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-manufacturing',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './manufacturing.component.html'
})
export class ManufacturingComponent implements OnInit {
  tab: 'boms' | 'work-orders' = 'boms';
  products: any[] = [];
  boms: any[] = [];
  workOrders: any[] = [];
  bomItems: any[] = [];
  selectedBom: any = null;
  message = '';
  error = '';

  showBom = false;
  bomForm: any = this.emptyBom();
  showItem = false;
  itemForm: any = { componentProductId: '', qty: 1, uom: 'Nos', scrapPercent: 0 };
  showWo = false;
  woForm: any = { bomId: '', productId: '', qtyPlanned: 1, dueDate: '' };
  opTarget: any = null;
  operations: any[] = [];
  opForm: any = { name: '', sequence: 1, minutesPlanned: 0 };

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<any>('/api/products?page=1&pageSize=500').subscribe({ next: r => this.products = r?.items ?? [], error: () => { this.error = 'Could not load products.'; } });
    this.load();
  }

  load(): void {
    this.http.get<any[]>('/api/manufacturing/boms').subscribe({ next: r => this.boms = r, error: () => this.error = 'Could not load BOMs.' });
    this.http.get<any[]>('/api/manufacturing/work-orders').subscribe({ next: r => this.workOrders = r, error: () => { this.error = 'Could not load work orders.'; } });
  }

  private emptyBom(): any { return { name: '', productId: '', version: '1', notes: '' }; }
  productName(id: string): string { return this.products.find(p => p.id === id)?.name || id?.slice(0, 8) || '—'; }
  bomName(id: string): string { return this.boms.find(b => b.id === id)?.name || id?.slice(0, 8) || '—'; }

  createBom(): void {
    const name = String(this.bomForm.name ?? '').trim();
    if (!name || !this.bomForm.productId) { this.error = 'BOM name and finished product are required.'; return; }
    this.message = ''; this.error = '';
    this.http.post<any>('/api/manufacturing/boms', { ...this.bomForm, name }).subscribe({
      next: () => { this.showBom = false; this.bomForm = this.emptyBom(); this.message = 'BOM created.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not create BOM.'
    });
  }

  openBom(b: any): void {
    this.selectedBom = b;
    this.http.get<any[]>(`/api/manufacturing/boms/${b.id}/items`).subscribe({ next: r => this.bomItems = r, error: (e: any) => this.error = e?.error?.error || 'Could not load BOM items.' });
  }

  addBomItem(): void {
    if (!this.selectedBom || !this.itemForm.componentProductId) { this.error = 'Pick a component product.'; return; }
    const qty = Number(this.itemForm.qty || 0);
    const scrapPercent = Number(this.itemForm.scrapPercent || 0);
    if (!(qty > 0)) { this.error = 'Component quantity must be greater than 0.'; return; }
    if (scrapPercent < 0 || scrapPercent > 100) { this.error = 'Scrap percent must be between 0 and 100.'; return; }
    this.http.post<any>(`/api/manufacturing/boms/${this.selectedBom.id}/items`, {
      componentProductId: this.itemForm.componentProductId,
      qty,
      uom: String(this.itemForm.uom ?? '').trim() || 'Nos',
      scrapPercent
    }).subscribe({
      next: () => { this.showItem = false; this.itemForm = { componentProductId: '', qty: 1, uom: 'Nos', scrapPercent: 0 }; this.message = 'Component added.'; this.openBom(this.selectedBom); },
      error: (e: any) => this.error = e?.error?.error || 'Could not add component.'
    });
  }

  createWo(): void {
    if (!this.woForm.bomId || !this.woForm.productId) { this.error = 'BOM and finished product are required.'; return; }
    const qtyPlanned = Number(this.woForm.qtyPlanned || 0);
    if (!(qtyPlanned > 0)) { this.error = 'Planned quantity must be greater than 0.'; return; }
    this.message = ''; this.error = '';
    this.http.post<any>('/api/manufacturing/work-orders', {
      bomId: this.woForm.bomId, productId: this.woForm.productId,
      qtyPlanned, dueDate: this.woForm.dueDate || null, status: 'released'
    }).subscribe({
      next: () => { this.showWo = false; this.message = 'Work order created.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not create work order.'
    });
  }

  setWoStatus(wo: any, status: string): void {
    this.http.post<any>(`/api/manufacturing/work-orders/${wo.id}/status`, { status }).subscribe({
      next: () => { this.message = `Work order ${status}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update work order.'
    });
  }

  completeWo(wo: any): void {
    if (!confirm('Complete this work order and post component issue + finished goods receipt?')) return;
    this.http.post<any>(`/api/manufacturing/work-orders/${wo.id}/complete`, {}).subscribe({
      next: () => { this.message = 'Work order completed; stock and FIFO layers posted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not complete work order.'
    });
  }

  openOps(wo: any): void {
    this.opTarget = wo;
    this.http.get<any[]>(`/api/manufacturing/work-orders/${wo.id}/operations`).subscribe({ next: r => this.operations = r, error: (e: any) => this.error = e?.error?.error || 'Could not load operations.' });
  }

  addOperation(): void {
    const name = String(this.opForm.name ?? '').trim();
    if (!this.opTarget || !name) { this.error = 'Operation name is required.'; return; }
    const sequence = Number(this.opForm.sequence || 1);
    const minutesPlanned = Number(this.opForm.minutesPlanned || 0);
    if (sequence < 1 || minutesPlanned < 0) { this.error = 'Sequence/minutes must be valid non-negative values.'; return; }
    this.http.post<any>(`/api/manufacturing/work-orders/${this.opTarget.id}/operations`, {
      name, sequence, minutesPlanned
    }).subscribe({
      next: () => { this.opForm = { name: '', sequence: this.operations.length + 1, minutesPlanned: 0 }; this.openOps(this.opTarget); },
      error: (e: any) => this.error = e?.error?.error || 'Could not add operation.'
    });
  }

  setOpStatus(op: any, status: string): void {
    let minutes = Number(op.minutesActual || 0);
    if (status === 'done') {
      const raw = prompt('Actual minutes?', String(op.minutesActual || op.minutesPlanned || 0));
      if (raw === null) return;
      minutes = Number(raw);
      if (Number.isNaN(minutes) || minutes < 0) { this.error = 'Actual minutes must be 0 or more.'; return; }
    }
    this.message = ''; this.error = '';
    this.http.post<any>(`/api/manufacturing/work-orders/${this.opTarget.id}/operations/${op.id}/status`, { status, minutesActual: minutes }).subscribe({
      next: () => this.openOps(this.opTarget),
      error: (e: any) => this.error = e?.error?.error || 'Could not update operation.'
    });
  }
}
