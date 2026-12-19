export interface NavItem {
  label: string;
  route: string;
  roles?: string[];
}

export interface NavGroup {
  label: string;
  items: NavItem[];
  roles?: string[];
}

export const OWNER_ADMIN = ['Owner', 'Admin'];
export const BUSINESS = ['Owner', 'Admin', 'Accountant', 'Staff', 'Approver'];
export const PEOPLE = ['Owner', 'Admin', 'HR', 'Accountant', 'Approver'];

/**
 * Single source of truth for the tenant app navigation.
 * Add a route here instead of editing the shell template.
 */
export const NAV_GROUPS: NavGroup[] = [
  {
    label: 'Overview',
    items: [{ label: 'Dashboard', route: '/dashboard' }]
  },
  {
    label: 'Sales',
    roles: BUSINESS,
    items: [
      { label: 'Invoices', route: '/invoices' },
      { label: 'New invoice', route: '/invoices/new' },
      { label: 'Orders', route: '/orders' },
      { label: 'Returns', route: '/returns' },
      { label: 'Deliveries', route: '/deliveries', roles: ['Owner', 'Admin', 'Accountant', 'Staff', 'Approver', 'Manager'] },
      { label: 'Receipts', route: '/receipts' },
      { label: 'Recurring invoices', route: '/recurring' },
    ]
  },
  {
    label: 'Purchasing',
    roles: BUSINESS,
    items: [
      { label: 'Purchases', route: '/purchases' },
      { label: 'Purchase orders', route: '/purchase-orders' },
      { label: 'Expenses', route: '/expenses' }
    ]
  },
  {
    label: 'Inventory',
    roles: BUSINESS,
    items: [
      { label: 'Products', route: '/products' },
      { label: 'Inventory', route: '/inventory' },
      { label: 'Batches', route: '/batches' },
      { label: 'Expiry', route: '/expiry' },
      { label: 'Manufacturing', route: '/manufacturing' }
    ]
  },
  {
    label: 'Accounting',
    roles: ['Owner', 'Admin', 'Accountant', 'Approver'],
    items: [
      { label: 'Accounting', route: '/accounting' },
      { label: 'GST / ITR', route: '/compliance' },
      { label: 'Reports', route: '/reports' }
    ]
  },
  {
    label: 'People',
    roles: PEOPLE,
    items: [
      { label: 'Clients', route: '/clients' },
      { label: 'HR', route: '/hr' },
      { label: 'Payroll', route: '/payroll' },
      { label: 'Payroll setup', route: '/payroll/setup' },
      { label: 'Advances', route: '/hr/advances' },
      { label: 'Leave balances', route: '/hr/leave-balances' },
      { label: 'Attendance locks', route: '/hr/attendance-locks' }
    ]
  },
  {
    label: 'CRM & projects',
    roles: BUSINESS,
    items: [{ label: 'CRM & projects', route: '/crm' }]
  },
  {
    label: 'Field sales',
    roles: ['Owner', 'Admin', 'Manager'],
    items: [
      { label: 'SFA dashboard', route: '/sfa' },
      { label: 'Dispatch board', route: '/deliveries/dispatch' }
    ]
  },
  {
    label: 'Settings',
    roles: OWNER_ADMIN,
    items: [
      { label: 'Settings', route: '/settings' },
      { label: 'Branches', route: '/branches' },
      { label: 'Profiles', route: '/admin/profiles' },
      { label: 'Templates', route: '/admin/templates' },
      { label: 'Print presets', route: '/admin/print-presets' },
      { label: 'Meta', route: '/admin/meta' },
      { label: 'Notifications', route: '/admin/notifications' },
      { label: 'E-way bill', route: '/admin/e-way-bill' },
      { label: 'UPI', route: '/admin/upi' },
      { label: 'Income tax', route: '/admin/income-tax' }
    ]
  },
  {
    label: 'Administration',
    roles: OWNER_ADMIN,
    items: [
      { label: 'Admin home', route: '/admin' },
      { label: 'User accounts', route: '/admin/accounts' },
      { label: 'ERP foundation', route: '/admin/foundation' },
      { label: 'Delivery persons', route: '/admin/delivery-persons' },
      { label: 'Client credits', route: '/admin/credits' },
      { label: 'System', route: '/admin/system' },
      { label: 'Tenants', route: '/admin/tenants' },
      { label: 'Maintenance', route: '/admin/maintenance' },
      { label: 'Audit log', route: '/admin/audit' },
      { label: 'Payroll reports', route: '/admin/payroll-reports' }
    ]
  },
  {
    label: 'Self service',
    items: [{ label: 'My workspace', route: '/admin/self' }]
  }
];

/** Keep only the groups and links the signed-in role may use. Empty role = show all (compat). */
export function visibleNavGroups(role: string | null | undefined): NavGroup[] {
  const normalized = (role ?? '').trim();
  if (!normalized) return NAV_GROUPS;

  const allowed = (roles?: string[]) =>
    !roles || roles.some(r => r.toLowerCase() === normalized.toLowerCase());

  return NAV_GROUPS
    .filter(group => allowed(group.roles))
    .map(group => ({ ...group, items: group.items.filter(item => allowed(item.roles)) }))
    .filter(group => group.items.length > 0);
}

export function findNavTitle(path: string): { section: string; title: string } {
  const clean = path.split('?')[0].split('#')[0];
  let best: { section: string; title: string; route: string } | null = null;

  for (const group of NAV_GROUPS) {
    for (const item of group.items) {
      if (clean === item.route || clean.startsWith(item.route + '/')) {
        if (!best || item.route.length > best.route.length) {
          best = { section: group.label, title: item.label, route: item.route };
        }
      }
    }
  }

  if (best) return { section: best.section, title: best.title };

  const last = clean.split('/').filter(Boolean).pop();
  const title = last ? last.replace(/-/g, ' ').replace(/\b\w/g, c => c.toUpperCase()) : 'Dashboard';
  return { section: 'Workspace', title };
}
