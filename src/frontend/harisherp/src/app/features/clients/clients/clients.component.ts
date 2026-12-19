import { Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ClientsService } from '../clients.service';

@Component({
  selector: 'app-clients',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './clients.component.html'
})
export class ClientsComponent {
  rows: any[] = [];
  search = '';
  message = '';
  error = '';
  loading = false;
  editing: any = null;

  private readonly destroyRef = inject(DestroyRef);

  constructor(private svc: ClientsService, private route: ActivatedRoute) {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.search = params.get('q') ?? '';
      void this.load();
    });
  }

  async load(): Promise<void> {
    this.loading = true;
    try {
      const res = await this.svc.list(1, 500);
      this.rows = res?.items ?? [];
    } catch {
      this.error = 'Could not load clients.';
    } finally {
      this.loading = false;
    }
  }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.rows;
    return this.rows.filter(c =>
      [c.name, c.phone, c.gstin, c.city, c.state, c.group, c.route]
        .some(v => String(v ?? '').toLowerCase().includes(q)));
  }

  outstanding(c: any): number {
    return Math.max(0, Number(c.balance ?? c.outstanding ?? 0));
  }

  startEdit(c: any): void {
    this.message = '';
    this.error = '';
    this.editing = { ...c };
  }

  saveEdit(): void {
    if (!this.editing) return;
    const body = { ...this.editing };
    delete body.id;
    this.svc.update(this.editing.id, body).subscribe({
      next: () => { this.editing = null; this.message = 'Client updated.'; void this.load(); },
      error: e => this.error = e?.error?.error || 'Could not update client.'
    });
  }

  remove(c: any): void {
    if (!confirm(`Delete ${c.name}? Invoices and receipts linked to this client may block deletion.`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(c.id).subscribe({
      next: () => { this.message = 'Client deleted.'; void this.load(); },
      error: e => this.error = e?.error?.error || 'Could not delete client.'
    });
  }
}
