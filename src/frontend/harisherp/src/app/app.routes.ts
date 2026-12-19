import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { roleGuard } from './core/auth/role.guard';
import { OWNER_ADMIN, BUSINESS, PEOPLE } from './core/navigation/nav.config';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent) },
  { path: 'auth/callback', loadComponent: () => import('./features/auth/callback/callback.component').then(m => m.CallbackComponent) },
  { path: 'invoices/print', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/print/invoice-print/invoice-print.component').then(m => m.InvoicePrintComponent) },
  {
    path: '',
    loadComponent: () => import('./layout/main-layout/main-layout.component').then(m => m.MainLayoutComponent),
    canActivate: [authGuard],
    children: [
      { path: 'dashboard', loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent) },
      { path: 'clients', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/clients/clients/clients.component').then(m => m.ClientsComponent) },
      { path: 'clients/new', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/clients/client-form/client-form.component').then(m => m.ClientFormComponent) },
      {
        path: 'clients/:id',
        canActivate: [roleGuard],
        data: { roles: PEOPLE },
        loadComponent: () => import('./features/clients/client-detail/client-detail.component').then(m => m.ClientDetailComponent)
      },
      { path: 'products', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/products/products/products.component').then(m => m.ProductsComponent) },
      { path: 'products/new', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/products/product-form/product-form.component').then(m => m.ProductFormComponent) },
      { path: 'invoices', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/invoices/invoices/invoices.component').then(m => m.InvoicesComponent) },
      { path: 'invoices/new', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/invoices/invoice-create/invoice-create.component').then(m => m.InvoiceCreateComponent) },
      {
        path: 'invoices/:id',
        canActivate: [roleGuard],
        data: { roles: BUSINESS },
        loadComponent: () => import('./features/invoices/invoice-detail/invoice-detail.component').then(m => m.InvoiceDetailComponent)
      },
      { path: 'purchases', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/purchases/purchases/purchases.component').then(m => m.PurchasesComponent) },
      {
        path: 'receipts',
        canActivate: [roleGuard],
        data: { roles: BUSINESS },
        loadComponent: () => import('./features/receipts/receipts/receipts.component').then(m => m.ReceiptsComponent)
      },
      { path: 'expenses', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/expenses/expenses/expenses.component').then(m => m.ExpensesComponent) },
      { path: 'expiry', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/expiry/expiry/expiry.component').then(m => m.ExpiryComponent) },
      { path: 'deliveries', canActivate: [roleGuard], data: { roles: [...BUSINESS, 'Manager'] }, loadComponent: () => import('./features/deliveries/deliveries/deliveries.component').then(m => m.DeliveriesComponent) },
      {
        path: 'deliveries/dispatch',
        canActivate: [roleGuard],
        data: { roles: ['Owner', 'Admin', 'Manager'] },
        loadComponent: () => import('./features/deliveries/dispatch/dispatch.component').then(m => m.DispatchComponent)
      },
      {
        path: 'sfa',
        canActivate: [roleGuard],
        data: { roles: ['Owner', 'Admin', 'Manager'] },
        loadComponent: () => import('./features/sfa/sfa-dashboard.component').then(m => m.SfaDashboardComponent)
      },
      { path: 'reports', canActivate: [roleGuard], data: { roles: ['Owner', 'Admin', 'Accountant', 'Approver'] }, loadComponent: () => import('./features/reports/reports/reports.component').then(m => m.ReportsComponent) },
      { path: 'compliance', canActivate: [roleGuard], data: { roles: ['Owner', 'Admin', 'Accountant', 'Approver'] }, loadComponent: () => import('./features/compliance/compliance.component').then(m => m.ComplianceComponent) },
      { path: 'accounting', canActivate: [roleGuard], data: { roles: ['Owner', 'Admin', 'Accountant', 'Approver'] }, loadComponent: () => import('./features/accounting/accounting.component').then(m => m.AccountingComponent) },
      { path: 'settings', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/settings/settings/settings.component').then(m => m.SettingsComponent) },
      { path: 'hr', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/hr/hr/hr.component').then(m => m.HrComponent) },
      {
        path: 'hr/employees/:id',
        canActivate: [roleGuard],
        data: { roles: PEOPLE },
        loadComponent: () => import('./features/hr/employee-detail/employee-detail.component').then(m => m.EmployeeDetailComponent)
      },
      { path: 'hr/advances', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/hr/advances/advances.component').then(m => m.AdvancesComponent) },
      { path: 'hr/attendance-locks', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/hr/attendance-locks/attendance-locks.component').then(m => m.AttendanceLocksComponent) },
      { path: 'hr/leave-balances', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/hr/leave-balances/leave-balances.component').then(m => m.LeaveBalancesComponent) },
      { path: 'payroll/setup', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/payroll/payroll-setup/payroll-setup.component').then(m => m.PayrollSetupComponent) },
      { path: 'payroll', canActivate: [roleGuard], data: { roles: PEOPLE }, loadComponent: () => import('./features/payroll/payroll/payroll.component').then(m => m.PayrollComponent) },
      { path: 'returns', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/returns/return-orders/return-orders.component').then(m => m.ReturnOrdersComponent) },
      { path: 'orders', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/orders/orders/orders.component').then(m => m.OrdersComponent) },
      { path: 'purchase-orders', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/purchase-orders/purchase-orders/purchase-orders.component').then(m => m.PurchaseOrdersComponent) },
      { path: 'inventory', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/inventory/inventory.component').then(m => m.InventoryComponent) },
      { path: 'manufacturing', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/manufacturing/manufacturing.component').then(m => m.ManufacturingComponent) },
      { path: 'crm', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/crm-projects/crm-projects.component').then(m => m.CrmProjectsComponent) },
      { path: 'projects', redirectTo: 'crm', pathMatch: 'full' },
      { path: 'branches', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/branches/branches/branches.component').then(m => m.BranchesComponent) },
      { path: 'recurring', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/recurring/recurring/recurring.component').then(m => m.RecurringComponent) },
      { path: 'admin', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/admin.component').then(m => m.AdminComponent) },
      { path: 'admin/delivery-persons', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/delivery-persons.component').then(m => m.DeliveryPersonsComponent) },
      { path: 'admin/profiles', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/profiles.component').then(m => m.ProfilesComponent) },
      { path: 'admin/templates', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/templates.component').then(m => m.TemplatesComponent) },
      { path: 'admin/print-presets', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/print-presets.component').then(m => m.PrintPresetsComponent) },
      { path: 'admin/meta', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/meta.component').then(m => m.MetaComponent) },
      { path: 'admin/notifications', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/notifications-admin.component').then(m => m.NotificationsAdminComponent) },
      { path: 'admin/system', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/system-admin.component').then(m => m.SystemAdminComponent) },
      { path: 'admin/tenants', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/tenants-admin.component').then(m => m.TenantsAdminComponent) },
      { path: 'admin/maintenance', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/maintenance.component').then(m => m.MaintenanceComponent) },
      { path: 'batches', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/admin/batches.component').then(m => m.BatchesComponent) },
      { path: 'admin/e-way-bill', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/e-way-bill.component').then(m => m.EWayBillComponent) },
      { path: 'admin/upi', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/upi.component').then(m => m.UpiComponent) },
      { path: 'admin/income-tax', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/income-tax.component').then(m => m.IncomeTaxComponent) },
      { path: 'admin/self', loadComponent: () => import('./features/admin/self.component').then(m => m.SelfComponent) },
      { path: 'admin/credits', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/client-credits.component').then(m => m.ClientCreditsComponent) },
      { path: 'admin/payroll-reports', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/payroll-reports-admin.component').then(m => m.PayrollReportsAdminComponent) },
      { path: 'admin/audit', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/audit-log.component').then(m => m.AuditLogComponent) },
      { path: 'admin/accounts', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/accounts-admin.component').then(m => m.AccountsAdminComponent) },
      { path: 'admin/foundation', canActivate: [roleGuard], data: { roles: OWNER_ADMIN }, loadComponent: () => import('./features/admin/foundation-admin.component').then(m => m.FoundationAdminComponent) },
      { path: 'print-preview', canActivate: [roleGuard], data: { roles: BUSINESS }, loadComponent: () => import('./features/print/print-preview/print-preview.component').then(m => m.PrintPreviewComponent) },
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' }
    ]
  },
  { path: '**', redirectTo: '' }
];
