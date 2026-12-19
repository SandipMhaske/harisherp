import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { DeliveriesService } from '../deliveries.service';

function localIsoDate(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

const STATUSES = ['ready-for-delivery','assigned','picked-up','out-for-delivery','arrived','delivered','partially-delivered','failed','returned','cancelled','closed'];

@Component({
  selector: 'app-deliveries',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './deliveries.component.html'
})
export class DeliveriesComponent implements OnInit {
  rows: any[] = [];
  deliveryPersons: any[] = [];
  employees: any[] = [];
  clients: any[] = [];
  invoices: any[] = [];
  message = '';
  error = '';
  search = '';
  statusFilter = '';
  showCreate = false;
  saving = false;
  editing: any = null;
  form: any = this.empty();
  personForm: any = { name:'', phone:'', employeeId:'', vehicleNo:'' };
  readonly statuses = STATUSES;

  constructor(private svc: DeliveriesService, private http: HttpClient) {}
  ngOnInit(): void { this.load(); }

  private empty(): any {
    return {
      billId: '', invoiceNumber: '', clientName: '', totalAmount: 0, deliveryPersonId: '', deliveryPersonName: '',
      outDate: localIsoDate(), note: '', status: 'ready-for-delivery', purpose: 'delivery', clientPhone: '', deliveryAddress: '', paymentMode: ''
    };
  }

  load(): void {
    this.svc.list().subscribe({
      next: rows => this.rows = rows,
      error: () => this.error = 'Could not load deliveries.'
    });
    this.svc.deliveryPersons().subscribe({ next: rows => this.deliveryPersons = rows, error: () => { this.error = 'Could not load delivery persons.'; } });
    this.http.get<any>('/api/clients?page=1&pageSize=500').subscribe({ next: r => this.clients = r?.items ?? [], error: () => { this.error = 'Could not load clients.'; } });
    this.http.get<any>('/api/bills?page=1&pageSize=100').subscribe({ next: r => this.invoices = r?.items ?? [], error: () => { this.error = 'Could not load invoices.'; } });
    this.http.get<any[]>('/api/employees').subscribe({ next: r => this.employees = r ?? [], error: () => { this.error = 'Could not load employees.'; } });
  }

  createPerson(): void {
    if (!this.personForm.name.trim()) { this.error = 'Delivery person name required.'; return; }
    this.http.post<any>('/api/delivery-persons', { ...this.personForm, employeeId: this.personForm.employeeId || null }).subscribe({
      next: () => { this.message = 'Delivery person saved.'; this.personForm = { name:'', phone:'', employeeId:'', vehicleNo:'' }; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not save delivery person.'
    });
  }

  get filtered(): any[] {
    const q = this.search.trim().toLowerCase();
    return this.rows.filter(d => {
      if (this.statusFilter && d.status !== this.statusFilter) return false;
      if (!q) return true;
      return [d.invoiceNumber, d.clientName, d.deliveryPersonName, d.note, d.purpose, d.status]
        .some(v => String(v ?? '').toLowerCase().includes(q));
    });
  }

  pickInvoice(): void {
    const inv = this.invoices.find(i => i.id === this.form.billId);
    if (!inv) return;
    this.form.invoiceNumber = inv.invoiceNumber;
    this.form.clientName = inv.clientName;
    this.form.totalAmount = inv.total;
  }

  pickPerson(): void {
    const p = this.deliveryPersons.find(x => x.id === this.form.deliveryPersonId);
    this.form.deliveryPersonName = p?.name || '';
  }

  create(): void {
    this.message = '';
    this.error = '';
    if (!this.form.invoiceNumber.trim() && !this.form.clientName.trim()) {
      this.error = 'Enter an invoice number or client name.'; return;
    }
    this.saving = true;
    this.svc.create({
      ...this.form,
      billId: this.form.billId || null,
      deliveryPersonId: this.form.deliveryPersonId || null,
      totalAmount: Number(this.form.totalAmount),
      clientPhone: this.form.clientPhone || null,
      deliveryAddress: this.form.deliveryAddress || null,
      paymentMode: this.form.paymentMode || null
    }).subscribe({
      next: () => {
        this.saving = false;
        this.showCreate = false;
        this.form = this.empty();
        this.message = 'Delivery created.';
        this.load();
      },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || 'Could not create delivery.'; }
    });
  }

  startEdit(d: any): void {
    this.message = '';
    this.error = '';
    this.editing = { ...d, outDate: d.outDate ? String(d.outDate).slice(0, 10) : '' };
  }

  saveEdit(): void {
    if (!this.editing) return;
    this.svc.update(this.editing.id, {
      deliveryPersonId: this.editing.deliveryPersonId || null,
      deliveryPersonName: this.editing.deliveryPersonName,
      outDate: this.editing.outDate || null,
      note: this.editing.note,
      status: this.editing.status,
      purpose: this.editing.purpose,
      paymentOutcome: this.editing.paymentOutcome,
      collectedAmount: Number(this.editing.collectedAmount ?? 0),
      clientPhone: this.editing.clientPhone || null,
      deliveryAddress: this.editing.deliveryAddress || null,
      paymentMode: this.editing.paymentMode || null,
      failureReason: this.editing.failureReason || null,
      recipientName: this.editing.recipientName || null
    }).subscribe({
      next: () => { this.editing = null; this.message = 'Delivery updated.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update delivery.'
    });
  }

  setStatus(d: any, status: string): void {
    this.message = '';
    this.error = '';
    this.svc.update(d.id, { status }).subscribe({
      next: () => { this.message = `Delivery marked ${status}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update delivery.'
    });
  }

  remove(d: any): void {
    if (!confirm(`Delete delivery for ${d.invoiceNumber || d.clientName}?`)) return;
    this.message = '';
    this.error = '';
    this.svc.remove(d.id).subscribe({
      next: () => { this.message = 'Delivery deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete delivery.'
    });
  }

  statusClass(status: string): string {
    if (status === 'delivered') return 'ok';
    if (status === 'cancelled') return 'bad';
    if (status === 'dispatched') return 'info';
    return 'warn';
  }
}



