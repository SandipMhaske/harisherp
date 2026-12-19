import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { DeliveriesService } from '../deliveries.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';
import { SignalrService } from '../../../core/realtime/signalr.service';

const CLOSED = new Set(['delivered', 'cancelled', 'closed', 'returned']);

@Component({
  selector: 'app-dispatch',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './dispatch.component.html',
  styles: [`
    .dispatch-grid { display: grid; grid-template-columns: minmax(0, 1fr) 320px; gap: 16px; align-items: start; }
    @media (max-width: 1100px) { .dispatch-grid { grid-template-columns: 1fr; } }
    .queue tr { cursor: pointer; }
    .queue tr.selected { background: #eff6ff; box-shadow: inset 3px 0 0 var(--brand); }
    .driver { display: flex; justify-content: space-between; align-items: center; width: 100%; gap: 8px; text-align: left; margin-bottom: 6px; }
    .driver.active { border-color: var(--brand); background: #eff6ff; }
    .driver small { display: block; color: var(--muted); }
    .chips { display: flex; gap: 6px; flex-wrap: wrap; margin-bottom: 12px; }
    .chips button.active { background: var(--brand); border-color: var(--brand); color: #fff; }
  `]
})
export class DispatchComponent implements OnInit {
  rows: any[] = [];
  drivers: any[] = [];
  activeLocations: any[] = [];
  summary: any = null;
  filter = '';
  search = '';
  selected: any = null;
  driverId = '';
  message = '';
  error = '';
  saving = false;

  readonly filters = [
    { key: '', label: 'All' },
    { key: 'unassigned', label: 'Unassigned' },
    { key: 'assigned', label: 'Assigned' },
    { key: 'in-transit', label: 'In transit' },
    { key: 'delivered', label: 'Delivered' },
    { key: 'failed', label: 'Failed' }
  ];

  constructor(private svc: DeliveriesService, private signalr: SignalrService) {}

  ngOnInit(): void {
    this.load();
    this.signalr.start();
    this.signalr.joinDesk();
    this.signalr.on('entityChanged', () => this.load());
  }

  load(): void {
    this.svc.list().subscribe({
      next: r => {
        this.rows = r ?? [];
        if (this.selected) this.selected = this.rows.find((d: any) => d.id === this.selected.id) ?? null;
      },
      error: () => this.error = 'Could not load deliveries.'
    });
    this.svc.deliveryPersons().subscribe({
      next: r => this.drivers = (r ?? []).filter((d: any) => d.active),
      error: () => { this.error = 'Could not load drivers.'; }
    });
    this.svc.summary().subscribe({ next: s => this.summary = s, error: () => { this.error = 'Could not load delivery summary.'; } });
    this.svc.activeLocations().subscribe({ next: r => this.activeLocations = r ?? [], error: () => { this.error = 'Could not load active locations.'; } });
  }

  get unassignedCount(): number {
    return this.rows.filter(d => !d.deliveryPersonId && !CLOSED.has(d.status)).length;
  }

  get codPendingLabel(): string {
    return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 })
      .format(Number(this.summary?.codPending || 0));
  }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    return this.rows.filter(d => {
      if (!this.matchesFilter(d)) return false;
      if (!q) return true;
      return [d.invoiceNumber, d.clientName, d.deliveryPersonName, d.status]
        .some(v => String(v ?? '').toLowerCase().includes(q));
    });
  }

  private matchesFilter(d: any): boolean {
    switch (this.filter) {
      case 'unassigned': return !d.deliveryPersonId && !CLOSED.has(d.status);
      case 'assigned': return !!d.deliveryPersonId && !CLOSED.has(d.status);
      case 'in-transit': return ['picked-up', 'out-for-delivery', 'in-transit', 'arrived', 'dispatched'].includes(d.status);
      case 'delivered': return d.status === 'delivered' || d.status === 'closed' || d.status === 'partially-delivered';
      case 'failed': return d.status === 'failed' || d.status === 'returned';
      default: return true;
    }
  }

  select(d: any): void {
    if (CLOSED.has(d.status)) return;
    this.selected = d;
    this.driverId = d.deliveryPersonId ?? '';
    this.message = '';
    this.error = '';
  }

  assignedCount(driverId: string): number {
    return this.rows.filter(d => d.deliveryPersonId === driverId && !CLOSED.has(d.status)).length;
  }

  get selectedDriver(): any {
    return this.drivers.find(d => d.id === this.driverId) ?? null;
  }

  assign(): void {
    if (!this.selected || !this.selectedDriver) { this.error = 'Select a delivery and a driver first.'; return; }
    this.saving = true;
    this.message = '';
    this.error = '';
    this.svc.update(this.selected.id, {
      deliveryPersonId: this.selectedDriver.id,
      deliveryPersonName: this.selectedDriver.name
    }).subscribe({
      next: () => {
        this.saving = false;
        this.message = `${this.selected.invoiceNumber || 'Delivery'} assigned to ${this.selectedDriver.name}.`;
        this.load();
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not assign delivery.'; }
    });
  }

  statusClass(status: string): string {
    if (status === 'delivered' || status === 'closed') return 'ok';
    if (status === 'failed' || status === 'returned' || status === 'cancelled') return 'bad';
    if (['out-for-delivery', 'in-transit', 'arrived', 'picked-up', 'dispatched'].includes(status)) return 'info';
    return 'warn';
  }
}
