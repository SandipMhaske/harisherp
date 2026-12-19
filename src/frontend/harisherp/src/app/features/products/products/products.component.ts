import { Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ProductsService } from '../products.service';
import { KpiCardComponent } from '../../../shared/components/kpi-card/kpi-card.component';

@Component({
  selector: 'app-products',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, KpiCardComponent],
  templateUrl: './products.component.html'
})
export class ProductsComponent {
  rows: any[] = [];
  search = '';
  message = '';
  error = '';
  editing: any = null;

  private readonly destroyRef = inject(DestroyRef);

  constructor(private svc: ProductsService, private route: ActivatedRoute) {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.search = params.get('q') ?? '';
      this.load();
    });
  }

  load(): void {
    this.svc.list(1, 500).subscribe({
      next: r => this.rows = r?.items ?? [],
      error: () => this.error = 'Could not load products.'
    });
  }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.rows;
    return this.rows.filter(p =>
      [p.name, p.hsn, p.unit, p.description].some(v => String(v ?? '').toLowerCase().includes(q)));
  }

  get lowStockCount(): number {
    return this.rows.filter(p => Number(p.stock ?? 0) <= Number(p.minStock ?? 0)).length;
  }

  get outOfStockCount(): number {
    return this.rows.filter(p => Number(p.stock ?? 0) <= 0).length;
  }

  get expiryTrackedCount(): number {
    return this.rows.filter(p => String(p.expiryTracking ?? '').trim() !== '').length;
  }

  stockClass(p: any): string {
    const stock = Number(p.stock ?? 0);
    if (stock <= 0) return 'bad';
    if (stock <= Number(p.minStock ?? 0)) return 'warn';
    return 'ok';
  }

  startEdit(p: any): void {
    this.message = '';
    this.error = '';
    this.editing = { ...p };
  }

  saveEdit(): void {
    if (!this.editing) return;
    const body: any = { ...this.editing };
    delete body.id;
    this.svc.update(this.editing.id, body).subscribe({
      next: () => { this.editing = null; this.message = 'Product updated.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update product.'
    });
  }

  remove(p: any): void {
    if (!confirm(`Delete ${p.name}? Stock moves, invoices and purchases may block deletion.`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(p.id).subscribe({
      next: () => { this.message = 'Product deleted.'; this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete product.'
    });
  }
}
