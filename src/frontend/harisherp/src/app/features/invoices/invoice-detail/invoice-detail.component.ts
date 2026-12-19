import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { InvoicesService } from '../invoices.service';

@Component({
  selector: 'app-invoice-detail',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './invoice-detail.component.html'
})
export class InvoiceDetailComponent implements OnInit {
  invoice: any = null;
  loading = true;
  error = '';

  constructor(private route: ActivatedRoute, private router: Router, private svc: InvoicesService) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) { this.error = 'Invoice not found.'; this.loading = false; return; }
    this.svc.get(id).subscribe({
      next: inv => { this.invoice = inv; this.loading = false; },
      error: e => { this.error = e?.error?.error || 'Could not load this invoice.'; this.loading = false; }
    });
  }

  get balance(): number {
    return Number(this.invoice?.total ?? 0) - Number(this.invoice?.paidAmount ?? 0);
  }

  get hasGst(): boolean {
    const i = this.invoice;
    return !!i && [i.cgst, i.sgst, i.utgst, i.igst, i.cess]
      .some(v => Number(v ?? 0) !== 0);
  }

  print(): void {
    this.router.navigate(['/invoices/print'], { state: { invoice: this.invoice }, queryParams: { id: this.invoice.id } });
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
