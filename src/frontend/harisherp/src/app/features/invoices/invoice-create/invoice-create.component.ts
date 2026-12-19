import { Component, HostListener, OnInit } from '@angular/core';

import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { InvoicesService } from '../invoices.service';
import { ReferenceService, StateRef } from '../../../core/reference/reference.service';
import { ClientsService } from '../../clients/clients.service';

const INVOICE_TYPES = ['tax-invoice', 'proforma', 'bill-of-supply', 'composition', 'credit-note', 'delivery-challan'];
const NO_GST_TYPES = ['bill-of-supply', 'composition', 'delivery-challan'];

@Component({
  selector: 'app-invoice-create',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './invoice-create.component.html'
})
export class InvoiceCreateComponent implements OnInit {
  clientName = '';
  invoiceType = 'tax-invoice';
  originalInvoiceRef = '';
  profileState = 'Maharashtra';
  clientState = 'Maharashtra';
  states: StateRef[] = [];
  taxInclusive = false;
  products: any[] = [];
  items: { productId?: string; quantity: number; rate: number; taxPercent: number }[] = [{ quantity: 1, rate: 0, taxPercent: 18 }];
  result: any = null;
  error = '';
  errors: { [key: string]: string } = {};
  numberPreview = '';
  clients: any[] = [];
  credit: any = null;
  creditSourceNumbers = '';
  creditAmount = 0;
  creditMessage = '';
  showNewClient = false;
  newClient = { name: '', phone: '', gstin: '', state: '', city: '', group: 'Other' };
  savingClient = false;
  saving = false;
  constructor(private svc: InvoicesService, private http: HttpClient, private router: Router, private route: ActivatedRoute, private refs: ReferenceService, private clientsSvc: ClientsService) {}
  ngOnInit(): void {
    const requested = this.route.snapshot.queryParamMap.get('type') ?? '';
    this.invoiceType = INVOICE_TYPES.includes(requested) ? requested : 'tax-invoice';
    this.clientName = this.route.snapshot.queryParamMap.get('client') ?? '';
    this.refs.states().subscribe(r => this.states = r);
    this.http.get<any>('/api/products').subscribe(r => this.products = r?.items ?? []);
    this.http.get<any>('/api/clients?pageSize=500').subscribe(r => this.clients = r?.items ?? []);
    this.refreshNumberPreview();
  }
  get showGST(): boolean { return !NO_GST_TYPES.includes(this.invoiceType); }

  @HostListener('window:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 's') {
      event.preventDefault();
      if (!this.result) this.submit();
    }
  }
  onInvoiceTypeChange(): void { this.refreshNumberPreview(); }
  clearFieldError(key: string): void { delete this.errors[key]; }
  startNewClient(): void {
    this.showNewClient = !this.showNewClient;
    if (this.showNewClient) this.newClient = { name: this.clientName.trim(), phone: '', gstin: '', state: this.clientState || '', city: '', group: 'Other' };
  }
  saveNewClient(): void {
    const name = this.newClient.name.trim();
    this.clearFieldError('newClient.name');
    if (!name) { this.errors['newClient.name'] = 'Client name is required.'; return; }
    this.savingClient = true; this.error = '';
    this.clientsSvc.create({ name, phone: this.newClient.phone, gstin: this.newClient.gstin, state: this.newClient.state, city: this.newClient.city, group: this.newClient.group || 'Other' })
      .subscribe({
        next: (r: any) => {
          this.savingClient = false;
          const created = r?.id ? r : { ...this.newClient, name };
          this.clients = [created, ...this.clients.filter(c => c.id !== created.id)];
          this.clientName = created.name;
          if (created.state) this.clientState = created.state;
          this.showNewClient = false;
        },
        error: (e: any) => { this.savingClient = false; this.error = e?.error?.error || e?.message || 'Failed to create client.'; }
      });
  }
  money(v: any): string { return Number(v || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); }
  private refreshNumberPreview(): void {
    this.svc.nextNumber(this.invoiceType).subscribe({
      next: (r) => this.numberPreview = r?.next ?? '',
      error: () => this.numberPreview = ''
    });
  }
  onProductChange(i: number): void {
    const p = this.products.find(x => x.id === this.items[i].productId);
    if (p) { this.items[i].rate = p.rate; this.items[i].taxPercent = p.taxPercent; }
  }
  addItem(): void { this.items.push({ quantity: 1, rate: 0, taxPercent: 18 }); this.errors = {}; }
  removeItem(i: number): void { this.items.splice(i, 1); this.errors = {}; }
  submit(): void {
    if (this.saving) return;
    this.error = '';
    this.errors = {};
    const clientName = this.clientName.trim();
    if (!clientName) this.errors['clientName'] = 'Client name is required.';
    if (this.invoiceType === 'credit-note' && !this.originalInvoiceRef.trim())
      this.errors['originalInvoiceRef'] = 'Original invoice reference is required for a credit note.';
    this.items.forEach((it, i) => {
      if (!(Number(it.quantity) > 0)) this.errors['item-' + i + '-quantity'] = 'Qty must be greater than 0.';
      if (!(Number(it.rate) >= 0)) this.errors['item-' + i + '-rate'] = 'Rate cannot be negative.';
      if (this.showGST && !(Number(it.taxPercent) >= 0 && Number(it.taxPercent) <= 100))
        this.errors['item-' + i + '-taxPercent'] = 'Tax % must be between 0 and 100.';
    });
    if (Object.keys(this.errors).length) { this.error = 'Fix the highlighted fields before saving.'; return; }
    const items = this.items;
    const payload: any = {
      clientName,
      invoiceType: this.invoiceType,
      originalInvoiceRef: this.originalInvoiceRef.trim(),
      profileState: this.profileState,
      clientState: this.clientState,
      taxInclusive: this.taxInclusive,
      showGST: this.showGST,
      items
    };
    const name = this.clientName.trim().toLowerCase();
    const client = this.clients.find(c => c.name.trim().toLowerCase() === name);
    if (client) payload.clientId = client.id;
    this.saving = true;
    if (!navigator.onLine) { this.createWithRetry(payload, 0); return; }
    this.svc.reserveNumber(this.invoiceType).subscribe({
      next: (r) => { payload.invoiceNumber = r?.value ?? ''; this.createWithRetry(payload, 20); },
      error: (e) => { this.saving = false; this.error = e?.error?.error || 'Failed'; }
    });
  }
  private createWithRetry(payload: any, retriesLeft: number): void {
    this.svc.create(payload).subscribe({
      next: (r) => { this.saving = false; this.result = r; this.offerCredit(r); },
      error: (e) => {
        if (e?.status === 409 && retriesLeft > 0 && navigator.onLine) {
          this.svc.reserveNumber(this.invoiceType).subscribe({
            next: (r) => { payload.invoiceNumber = r?.value ?? ''; this.createWithRetry(payload, retriesLeft - 1); },
            error: (err) => { this.saving = false; this.error = err?.error?.error || 'Failed'; }
          });
          return;
        }
        this.saving = false;
        this.error = e?.error?.error || 'Failed';
      }
    });
  }
  private offerCredit(invoice: any): void {
    this.credit = null;
    this.creditMessage = '';
    if (!invoice?.id || !invoice.clientId || this.invoiceType === 'credit-note') return;
    this.svc.getClientCredit(invoice.clientId).subscribe({
      next: (r) => {
        if (!(r?.available > 0.005)) return;
        this.credit = r;
        this.creditSourceNumbers = (r.sources ?? []).map((s: any) => s.invoiceNumber).join(', ');
        this.creditAmount = 0;
      },
      error: () => { this.creditMessage = 'Could not load available credit.'; }
    });
  }
  applyCredit(): void {
    if (!this.result?.id || !(this.creditAmount > 0)) { this.creditMessage = 'Enter an amount greater than zero'; return; }
    this.svc.applyCredit(this.result.id, this.creditAmount).subscribe({
      next: (r) => {
        this.creditMessage = `Applied ₹${r.amountApplied} from ${(r.sources ?? []).map((s: any) => s.invoiceNumber).join(', ')}`;
        this.credit = null;
      },
      error: (e) => this.creditMessage = typeof e?.error === 'string' ? e.error : e?.error?.error || 'Failed'
    });
  }
  skipCredit(): void { this.credit = null; this.creditMessage = ''; }
  back(): void { this.router.navigate(['/invoices']); }
  openPrint(): void { this.router.navigate(['/invoices/print'], { state: { invoice: this.result }, queryParams: { id: this.result.id } }); }
}