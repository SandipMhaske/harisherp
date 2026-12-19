import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-batches',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './batches.component.html'
})
export class BatchesComponent implements OnInit {
  rows: any[] = []; products: any[] = []; productFilter = ''; message=''; error='';
  form: any = this.empty(); editing = false;
  fefoProduct = ''; fefoQty = 0; fefoMinShelf = 0; fefoResult: any = null;
  ledgerBatchId = ''; ledger: any = null;
  serialProductId = ''; serialBatchId = ''; serialNumbers = '';

  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); this.http.get<any>('/api/products?page=1&pageSize=500').subscribe({ next: r => this.products = r?.items ?? [], error: () => { this.error = 'Could not load products.'; } }); }

  private empty(): any { return { productId: '', batchNumber: '', manufacturingDate: '', expiryDate: '', supplierName: '', supplierGstin: '', purchaseId: '', quantity: 0, availableQty: 0, purchaseRate: 0, mrp: 0, sellingPrice: 0 }; }

  load(): void { this.http.get<any[]>(`/api/batches${this.productFilter ? '?productId=' + this.productFilter : ''}`).subscribe({ next: r => this.rows = r, error: () => this.error='Could not load batches.' }); }

  productName(id: string): string { return this.products.find(p => p.id === id)?.name || '—'; }

  openNew(): void { this.form = this.empty(); this.editing = false; }
  openEdit(b: any): void { this.form = { ...b, manufacturingDate: b.manufacturingDate ? String(b.manufacturingDate).slice(0,10) : '', expiryDate: b.expiryDate ? String(b.expiryDate).slice(0,10) : '' }; this.editing = true; }

  save(): void {
    this.message=''; this.error='';
    const batchNumber = String(this.form.batchNumber ?? '').trim();
    if (!batchNumber) { this.error='Batch number is required.'; return; }
    if (!this.form.productId) { this.error='Pick a product.'; return; }
    const quantity = Number(this.form.quantity || 0);
    const availableQty = Number(this.form.availableQty || 0);
    const purchaseRate = Number(this.form.purchaseRate || 0);
    const mrp = Number(this.form.mrp || 0);
    const sellingPrice = Number(this.form.sellingPrice || 0);
    if ([quantity, availableQty, purchaseRate, mrp, sellingPrice].some(v => v < 0 || Number.isNaN(v))) { this.error='Batch quantities and prices cannot be negative.'; return; }
    if (availableQty > quantity && quantity > 0) { this.error='Available qty cannot be greater than quantity.'; return; }
    const body: any = { ...this.form, batchNumber, quantity, availableQty, purchaseRate, mrp, sellingPrice, manufacturingDate: this.form.manufacturingDate || null, expiryDate: this.form.expiryDate || null };
    const req = this.editing ? this.http.put<any>(`/api/batches/${this.form.id}`, body) : this.http.post<any>('/api/batches', body);
    req.subscribe({ next: () => { this.message='Saved.'; this.openNew(); this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not save batch.' });
  }

  remove(b: any): void { if (!confirm(`Delete batch ${b.batchNumber}?`)) return; this.http.delete(`/api/batches/${b.id}`).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not delete.' }); }

  action(b: any, action: string): void {
    this.message=''; this.error='';
    let qty = 0;
    if (['write-off','damage','supplier-return','quarantine'].includes(action)) {
      const input = prompt(`Qty for ${action} (max ${b.availableQty})`, String(Math.min(1, b.availableQty)));
      if (input === null) return; qty = Number(input);
      if (!(qty > 0)) { this.error='qty must be > 0'; return; }
    }
    const reason = action === 'write-off' || action === 'supplier-return' ? (prompt('Reason', action) ?? '') : '';
    this.http.post<any>(`/api/batches/${b.id}/action`, { action, qty, reason }).subscribe({ next: () => { this.message='Done.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || e?.error?.errors?.join?.(', ') || 'Action failed.' });
  }

  fefo(): void { this.error=''; if (!this.fefoProduct) { this.error='Pick a product.'; return; } if (!(Number(this.fefoQty) > 0)) { this.error='Enter a quantity greater than 0.'; return; } this.http.get<any>(`/api/batches/fefo?productId=${this.fefoProduct}&qty=${this.fefoQty}`).subscribe({ next: r => this.fefoResult = r, error: (e: any) => this.error = e?.error?.error || 'FEFO check failed.' }); }
  consumeFefo(): void { this.message=''; this.error=''; if (!this.fefoProduct) { this.error='Pick a product.'; return; } if (!(Number(this.fefoQty) > 0)) { this.error='Enter a quantity greater than 0.'; return; } this.http.post<any>('/api/batches/fefo/consume', { productId: this.fefoProduct, qty: Number(this.fefoQty), minShelfDays: Number(this.fefoMinShelf) }).subscribe({ next: r => { this.fefoResult=r; this.message='Consumed FEFO.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || e?.error?.errors?.join?.(', ') || 'Consume failed.' }); }

  viewLedger(b: any): void { this.ledgerBatchId = b.id; this.http.get<any>(`/api/batches/${b.id}/ledger`).subscribe({ next: r => this.ledger = r, error: () => this.error='Could not load ledger.' }); }

  assignSerials(): void {
    this.message=''; this.error='';
    if (!this.serialProductId || !this.serialNumbers.trim()) { this.error='Pick product and enter serials'; return; }
    this.http.post<any>('/api/inventory-ops/serials/assign', { productId: this.serialProductId, batchId: this.serialBatchId || null, serialNumbers: this.serialNumbers }).subscribe({
      next: (r: any) => { this.message = `Assigned ${r?.added ?? 0} serial(s).`; this.serialNumbers=''; },
      error: (e: any) => this.error = e?.error?.error || 'Could not assign serials.'
    });
  }
}
