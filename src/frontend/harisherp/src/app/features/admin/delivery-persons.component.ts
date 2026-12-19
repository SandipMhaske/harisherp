import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-delivery-persons',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <h2>Delivery persons</h2>
          <p class="muted" style="margin:4px 0 0">Drivers who can be assigned deliveries. Link an employee to enable driver login.</p>
        </div>
        <span class="muted">{{ rows.length }} total · {{ activeCount }} active</span>
      </div>
      @if (message) { <p class="message ok">{{ message }}</p> }
      @if (error) { <p class="message error" role="alert">{{ error }}</p> }
      <div class="card">
        <h3>Add person</h3>
        <div class="grid">
          <label class="field">Name <input [(ngModel)]="name" /></label>
          <label class="field">Phone <input [(ngModel)]="phone" /></label>
          <label class="field">Employee (for driver login)
            <select [(ngModel)]="employeeId">
              <option value="">No login link</option>
              @for (e of employees; track e.id) { <option [value]="e.id">{{ e.name }}</option> }
            </select>
          </label>
          <label class="field">Vehicle no <input [(ngModel)]="vehicleNo" placeholder="MH 12 AB 1234" /></label>
          <label class="field"><span>&nbsp;</span><span><input type="checkbox" [(ngModel)]="active" /> Active</span></label>
          <div class="field" style="justify-content:flex-end">
            <label>&nbsp;</label>
            <button class="primary" type="button" (click)="create()">Add person</button>
          </div>
        </div>
      </div>
      <div class="card">
        <h3>Drivers</h3>
        <table class="data-table">
          <thead><tr><th>Name</th><th>Phone</th><th>Employee</th><th>Vehicle</th><th>Status</th><th></th></tr></thead>
          <tbody>
            @for (d of rows; track d.id) {
              <tr>
                <td data-label="Name"><strong>{{ d.name }}</strong></td>
                <td data-label="Phone">{{ d.phone || '—' }}</td>
                <td data-label="Employee">{{ employeeName(d.employeeId) }}</td>
                <td data-label="Vehicle">{{ d.vehicleNo || '—' }}</td>
                <td data-label="Status"><span class="badge" [class.ok]="d.active" [class.bad]="!d.active">{{ d.active ? 'active' : 'inactive' }}</span></td>
                <td class="row-actions" data-label="Actions"><button type="button" class="danger" (click)="remove(d)">Delete</button></td>
              </tr>
            } @empty { <tr><td colspan="6" class="muted">No delivery persons yet. Add one above.</td></tr> }
          </tbody>
        </table>
      </div>
    </div>`
})
export class DeliveryPersonsComponent implements OnInit {
  rows: any[] = [];
  employees: any[] = [];
  name = ''; phone = ''; employeeId = ''; vehicleNo = ''; active = true; message = ''; error = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); }
  get activeCount(): number { return this.rows.filter(d => d.active).length; }
  load(): void {
    this.http.get<any[]>('/api/delivery-persons').subscribe({ next: r => this.rows = r, error: () => this.error = 'Could not load delivery persons.' });
    this.http.get<any[]>('/api/employees').subscribe({ next: r => this.employees = r ?? [], error: () => { this.error = 'Could not load employees.'; } });
  }
  employeeName(id: string): string { return this.employees.find(e => e.id === id)?.name || '—'; }
  create(): void {
    this.message = ''; this.error = '';
    const name = this.name.trim();
    if (!name) { this.error = 'Name is required.'; return; }
    this.http.post<any>('/api/delivery-persons', {
      name, phone: this.phone.trim(), active: this.active,
      employeeId: this.employeeId || null, vehicleNo: this.vehicleNo.trim()
    }).subscribe({
      next: () => { this.name=''; this.phone=''; this.employeeId=''; this.vehicleNo=''; this.active=true; this.message='Delivery person added.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not add delivery person.'
    });
  }
  remove(d: any): void {
    if (!confirm(`Delete ${d.name}?`)) return;
    this.message = ''; this.error = '';
    this.http.delete(`/api/delivery-persons/${d.id}`).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not delete delivery person.' });
  }
}
