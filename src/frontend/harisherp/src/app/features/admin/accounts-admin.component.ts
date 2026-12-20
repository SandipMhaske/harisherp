import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { AUTH_API } from '../../core/auth/auth.config';

@Component({
  selector: 'app-accounts-admin',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="page">
      <div class="page-head"><h2>User accounts</h2><span class="muted">{{ rows.length }} total</span></div>
      @if (message) { <p class="message ok">{{ message }}</p> }
      @if (error) { <p class="message error">{{ error }}</p> }

      <div class="card">
        <h3>Create account</h3>
        <div class="toolbar">
          <label class="field">Username <input [(ngModel)]="form.username" /></label>
          <label class="field">Name <input [(ngModel)]="form.name" /></label>
          <label class="field">Email <input [(ngModel)]="form.email" /></label>
          <label class="field">Password <input type="password" [(ngModel)]="form.password" /></label>
          <label class="field">Role
            <select [(ngModel)]="form.role">
              @for (r of roles; track r) { <option [value]="r">{{ r }}</option> }
            </select>
          </label>
          <label class="field">Employee
            <select [(ngModel)]="form.employeeId">
              <option value="">No link</option>
              @for (e of employees; track e.id) { <option [value]="e.id">{{ e.name }}</option> }
            </select>
          </label>
          <button class="primary" type="button" (click)="create()">Create</button>
        </div>
      </div>

      <table>
        <thead><tr><th>Username</th><th>Name</th><th>Email</th><th>Role</th><th>Employee</th><th></th></tr></thead>
        <tbody>
          @for (u of rows; track u.userName) {
            <tr>
              <td><strong>{{ u.userName }}</strong></td>
              <td>{{ u.name || '—' }}</td>
              <td>{{ u.email || '—' }}</td>
              <td>
                <select [ngModel]="u.role" (ngModelChange)="setRole(u, $event)">
                  @for (r of roles; track r) { <option [value]="r">{{ r }}</option> }
                </select>
              </td>
              <td>
                <select [ngModel]="u.employeeId || ''" (ngModelChange)="setEmployee(u, $event)">
                  <option value="">No link</option>
                  @for (e of employees; track e.id) { <option [value]="e.id">{{ e.name }}</option> }
                </select>
              </td>
              <td><button type="button" class="danger" (click)="remove(u)">Delete</button></td>
            </tr>
          } @empty { <tr><td colspan="6" class="muted">No accounts.</td></tr> }
        </tbody>
      </table>
    </div>`
})
export class AccountsAdminComponent implements OnInit {
  rows: any[] = [];
  roles: string[] = ['Owner', 'Admin', 'Accountant', 'Employee', 'Approver', 'HR', 'Salesman', 'Manager'];
  employees: any[] = [];
  form = { username: '', name: '', email: '', password: '', role: 'Employee', employeeId: '' };
  message = ''; error = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); this.loadRoles(); this.loadEmployees(); }
  load(): void { this.http.get<any[]>(`${AUTH_API}/accounts`).subscribe({ next: r => this.rows = r, error: () => this.error = 'Could not load accounts.' }); }
  loadRoles(): void {
    this.http.get<any[]>(`${AUTH_API}/roles`).subscribe({
      next: r => {
        const keys = (r ?? []).map(x => typeof x === 'string' ? x : x?.key).filter((x): x is string => !!x);
        if (keys.length) this.roles = keys;
      },
      error: () => { this.error = 'Could not load roles.'; }
    });
  }
  loadEmployees(): void {
    this.http.get<any[]>('/api/employees').subscribe({ next: r => this.employees = r ?? [], error: () => { /* employee linkage is optional */ } });
  }
  create(): void {
    this.message = ''; this.error = '';
    const username = this.form.username.trim();
    const password = this.form.password;
    if (!username || !password) { this.error = 'Username and password are required.'; return; }
    this.http.post(`${AUTH_API}/accounts`, { ...this.form, username, employeeId: this.form.employeeId || null }).subscribe({
      next: () => { this.message = 'Account created.'; this.form = { username: '', name: '', email: '', password: '', role: 'Employee', employeeId: '' }; this.load(); },
      error: (e: any) => this.error = e?.error?.error || e?.error?.title || 'Could not create account.'
    });
  }
  setRole(u: any, role: string): void {
    this.message = ''; this.error = '';
    this.http.put(`${AUTH_API}/accounts/${encodeURIComponent(u.userName)}/role`, { role }).subscribe({
      next: () => { this.message = `Role updated for ${u.userName}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update role.'
    });
  }
  setEmployee(u: any, employeeId: string): void {
    this.message = ''; this.error = '';
    this.http.put(`${AUTH_API}/accounts/${encodeURIComponent(u.userName)}/employee`, { employeeId: employeeId || null }).subscribe({
      next: () => { this.message = `Employee updated for ${u.userName}.`; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not update employee link.'
    });
  }
  remove(u: any): void {
    if (!confirm(`Delete account ${u.userName}?`)) return;
    this.message = ''; this.error = '';
    this.http.delete(`${AUTH_API}/accounts/${encodeURIComponent(u.userName)}`).subscribe({
      next: () => { this.message = 'Deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete.'
    });
  }
}
