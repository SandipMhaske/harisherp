import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { PurchaseOrdersService } from '../purchase-orders.service';

function localIsoDate(): string { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; }

@Component({ selector: 'app-purchase-orders', standalone: true, imports: [CommonModule, FormsModule, RouterLink], templateUrl: './purchase-orders.component.html' })
export class PurchaseOrdersComponent implements OnInit {
  rows: any[] = []; totalCount = 0; page = 1; pageSize = 50; message = ''; error = ''; loading = true;
  showCreate = false; saving = false; form: any = this.empty();
  receiveTarget: any = null;
  receiveLines: any[] = [];

  constructor(private svc: PurchaseOrdersService) {}
  ngOnInit(): void { this.load(); }

  private empty(): any { return { purchaseOrderNumber: '', orderDate: localIsoDate(), expectedDate: '', supplierName: '', supplierAddress: '', supplierGstin: '', applyRoundOff: false, pricesIncludeTax: false, interstate: false, note: '', items: [this.emptyItem()] }; }
  private emptyItem(): any { return { productId: null, name: '', hsn: '', quantity: 1, rate: 0, taxPercent: 0, cessPercent: 0 }; }

  load(): void { this.loading = true; this.svc.list(this.page, this.pageSize).subscribe({ next: r => { this.rows = r?.items ?? []; this.totalCount = r?.totalCount ?? this.rows.length; this.loading = false; }, error: (e: any) => { this.error = e?.error?.error || 'Could not load purchase orders.'; this.loading = false; } }); }

  addItem(): void { this.form.items.push(this.emptyItem()); }
  removeItem(i: number): void { if (this.form.items.length === 1) this.form.items[0] = this.emptyItem(); else this.form.items.splice(i, 1); }
  lineTotal(i: any): number { return Number(i.quantity || 0) * Number(i.rate || 0); }

  openCreate(): void { this.message=''; this.error=''; this.form=this.empty(); this.showCreate=true; }

  create(): void {
    this.message=''; this.error='';
    const supplierName = this.form.supplierName.trim();
    if (!supplierName) { this.error='Supplier name is required.'; return; }
    if (!this.form.orderDate) { this.error='Order date is required.'; return; }
    const items = this.form.items
      .filter((i: any) => i.name?.trim())
      .map((i: any) => ({ productId: i.productId || null, name: i.name.trim(), hsn: String(i.hsn ?? '').trim(), quantity: Number(i.quantity), rate: Number(i.rate), taxPercent: Number(i.taxPercent), cessPercent: Number(i.cessPercent) }));
    if (!items.length) { this.error='Add at least one item name.'; return; }
    if (items.some((i: any) => !(i.quantity > 0))) { this.error='Each item quantity must be greater than 0.'; return; }
    if (items.some((i: any) => i.rate < 0 || i.taxPercent < 0 || i.cessPercent < 0)) { this.error='Item rate/tax cannot be negative.'; return; }
    this.saving=true;
    this.svc.create({ ...this.form, supplierName, expectedDate: this.form.expectedDate || null, items }).subscribe({
      next: () => { this.saving=false; this.showCreate=false; this.form=this.empty(); this.message='Purchase order created.'; this.load(); },
      error: (e: any) => { this.saving=false; this.error=e?.error?.error || 'Could not create.'; }
    });
  }

  receive(o: any): void {
    this.message=''; this.error='';
    this.receiveTarget = o;
    this.receiveLines = (o.items ?? []).filter((i: any) => i.productId).map((i: any) => ({
      productId: i.productId, name: i.name, qty: Math.max(0, Number(i.quantity || 0) - Number(i.receivedQuantity || 0)), serialNumbers: ''
    }));
  }

  submitReceive(): void {
    if (!this.receiveTarget) return;
    this.message=''; this.error=''; this.saving=true;
    const lines = this.receiveLines.filter(l => l.productId).map(l => ({
      productId: l.productId,
      serialNumbers: String(l.serialNumbers || '').split(',').map((s: string) => s.trim()).filter(Boolean)
    }));
    this.svc.receiveWithSerials(this.receiveTarget.id, { lines }).subscribe({
      next: () => { this.saving=false; this.receiveTarget=null; this.message='Received; stock and cost layers updated.'; this.load(); },
      error: (e: any) => { this.saving=false; this.error=e?.error?.error || 'Could not receive.'; }
    });
  }
  convert(o: any): void { this.message=''; this.error=''; this.svc.convert(o.id).subscribe({ next: r => { this.message=`Billed ${r?.invoiceNumber ?? o.purchaseOrderNumber}. Pay in Purchases.`; this.load(); }, error: (e: any) => this.error=e?.error?.error || 'Could not bill.' }); }
  remove(o: any): void { if (!confirm(`Delete ${o.purchaseOrderNumber}?`)) return; this.message=''; this.error=''; this.svc.remove(o.id).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: (e: any) => this.error=e?.error?.error || 'Could not delete.' }); }
}
