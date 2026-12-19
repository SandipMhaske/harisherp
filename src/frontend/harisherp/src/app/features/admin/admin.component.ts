import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './admin.component.html'
})
export class AdminComponent {
  readonly sections = [
    { link: '/admin/accounts', label: 'User accounts', desc: 'Create users, assign roles, remove accounts' },
    { link: '/admin/audit', label: 'Audit trail', desc: 'Read-only append-only log; Owner/Admin; filter by action/date' },
    { link: '/admin/delivery-persons', label: 'Delivery persons', desc: 'CRUD · GET/POST/DELETE /api/delivery-persons' },
    { link: '/admin/profiles', label: 'Business profiles', desc: 'CRUD · GET/POST/DELETE /api/profiles' },
    { link: '/admin/templates', label: 'Print templates', desc: 'CRUD · GET/POST/DELETE /api/templates' },
    { link: '/admin/print-presets', label: 'Print presets', desc: 'GET /api/print-settings/presets' },
    { link: '/admin/meta', label: 'Meta & counters', desc: 'GET/POST /api/meta/{key} · /increment' },
    { link: '/admin/notifications', label: 'Notifications', desc: 'List/run/test · VAPID · subscriptions' },
    { link: '/admin/system', label: 'System & config', desc: 'Version · config · control panel' },
    { link: '/admin/tenants', label: 'Tenant / branch', desc: 'Signed-in tenant scope and branch list (read-only)' },
    { link: '/admin/maintenance', label: 'Maintenance', desc: 'Reconcile · export' },
    { link: '/batches', label: 'Batches', desc: 'CRUD · FEFO · actions' },
    { link: '/admin/e-way-bill', label: 'E-way bill', desc: 'GET /api/eway-bill/{invoiceId}' },
    { link: '/admin/upi', label: 'UPI QR', desc: 'GET /api/upi/uri · /qr' },
    { link: '/admin/income-tax', label: 'Income tax', desc: 'Compute · compare · ITR-4 · bank CSV' },
    { link: '/admin/self', label: 'Self service', desc: 'GET /api/self · POST /api/self/leave' },
    { link: '/admin/credits', label: 'Client credits', desc: 'Credit · apply-credit' },
    { link: '/admin/payroll-reports', label: 'Payroll reports', desc: 'Register · departments · summary · payments · audit' }
  ];
}
