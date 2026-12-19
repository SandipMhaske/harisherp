import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';
import { RecurringService } from '../recurring.service';

@Component({
  selector: 'app-recurring',
  standalone: true,
  imports: [CommonModule, FormsModule, KpiCardComponent],
  templateUrl: './recurring.component.html',
  styleUrl: './recurring.component.css'
})
export class RecurringComponent implements OnInit {
  rows: any[] = [];
  editingId: string | null = null;
  message = '';
  form: any = this.emptyForm();

  constructor(private svc: RecurringService) {}

  ngOnInit(): void { this.load(); }

  save(): void {
    this.message = '';
    const name = String(this.form.name ?? '').trim();
    const itemName = String(this.form.itemName ?? '').trim();
    const quantity = Number(this.form.quantity);
    const rate = Number(this.form.rate);
    const taxPercent = Number(this.form.taxPercent);
    const discount = Number(this.form.discount);
    if (!name) { this.message = 'Template name is required.'; return; }
    if (!itemName) { this.message = 'Item name is required.'; return; }
    if (!(quantity > 0)) { this.message = 'Quantity must be greater than 0.'; return; }
    if (!(rate > 0)) { this.message = 'Rate must be greater than 0.'; return; }
    if (taxPercent < 0 || discount < 0) { this.message = 'Tax and discount cannot be negative.'; return; }
    const body: any = {
      Name: name,
      Enabled: !!this.form.enabled,
      Frequency: this.form.frequency,
      Interval: Number(this.form.interval) || 1,
      NextDate: this.form.nextDate || null,
      EndMode: 'none',
      MaxOccurrences: 0,
      Occurrences: this.form.occurrences || 0,
      InvoiceSnapshotJson: JSON.stringify({
        invoiceType: this.form.invoiceType,
        clientName: String(this.form.clientName ?? '').trim(),
        showGST: this.form.invoiceType !== 'bill-of-supply' && this.form.invoiceType !== 'composition' && this.form.invoiceType !== 'delivery-challan',
        items: [{
          name: itemName,
          hsn: String(this.form.hsn ?? '').trim(),
          quantity,
          rate,
          taxPercent,
          discount
        }]
      })
    };
    const request = this.editingId ? this.svc.update(this.editingId, body) : this.svc.create(body);
    request.subscribe({
      next: () => { this.message = this.editingId ? 'Template updated.' : 'Template saved.'; this.reset(); this.load(); },
      error: err => this.message = err?.error?.error || 'Could not save template.'
    });
  }

  meta(row: any): any {
    try { return JSON.parse(row.invoiceSnapshotJson || '{}'); } catch { return {}; }
  }

  get enabledCount(): number { return this.rows.filter(r => !!r.enabled).length; }
  get scheduledCount(): number { return this.rows.filter(r => !!r.enabled && !!r.nextDate).length; }
  get occurrences(): number { return this.rows.reduce((sum, r) => sum + Number(r.occurrences || 0), 0); }

  edit(row: any): void {
    const snapshot = this.meta(row);
    const item = snapshot.items?.[0] || {};
    this.editingId = row.id;
    this.form = {
      ...this.emptyForm(),
      name: row.name,
      enabled: row.enabled,
      frequency: row.frequency,
      interval: row.interval,
      nextDate: row.nextDate ? row.nextDate.slice(0, 10) : '',
      occurrences: row.occurrences,
      invoiceType: snapshot.invoiceType || 'tax-invoice',
      clientName: snapshot.clientName || '',
      itemName: item.name || '',
      hsn: item.hsn || '',
      quantity: item.quantity ?? 1,
      rate: item.rate ?? 0,
      taxPercent: item.taxPercent ?? 0,
      discount: item.discount ?? 0
    };
  }

  generate(row: any): void {
    this.svc.generateNow(row.id).subscribe({
      next: r => { this.message = r?.invoiceNumber ? `Generated ${r.invoiceNumber}.` : 'Invoice generated.'; this.load(); },
      error: err => this.message = err?.error?.error || 'Could not generate invoice.'
    });
  }

  remove(row: any): void {
    this.message = '';
    if (!window.confirm(`Delete recurring template "${row.name}"?`)) return;
    this.svc.delete(row.id).subscribe({ next: () => this.load(), error: err => this.message = err?.error?.error || 'Could not delete template.' });
  }

  reset(): void { this.editingId = null; this.form = this.emptyForm(); }

  private load(): void {
    this.svc.list().subscribe({
      next: rows => this.rows = rows || [],
      error: err => this.message = err?.error?.error || 'Could not load recurring invoices.'
    });
  }

  private emptyForm(): any {
    return {
      name: '', enabled: true, frequency: 'monthly', interval: 1, nextDate: '', occurrences: 0,
      invoiceType: 'tax-invoice', clientName: '', itemName: '', hsn: '', quantity: 1, rate: 0, taxPercent: 0, discount: 0
    };
  }
}
