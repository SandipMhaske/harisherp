import { Route, Routes } from '@angular/router';
import { routes } from '../../app.routes';
import { findNavTitle, visibleNavGroups } from './nav.config';

function collectPaths(routeList: Routes, prefix = ''): string[] {
  const paths: string[] = [];
  for (const route of routeList) {
    const path = [prefix, route.path].filter(Boolean).join('/');
    if (route.children?.length) {
      paths.push(...collectPaths(route.children, path));
    } else if (route.path && route.path !== '**') {
      paths.push('/' + path);
    }
  }
  return paths;
}

describe('navigation config', () => {
  it('shows all groups when the role is unknown', () => {
    const groups = visibleNavGroups('');
    expect(groups.some(g => g.label === 'Administration')).toBe(true);
    expect(groups.some(g => g.label === 'Sales')).toBe(true);
  });

  it('limits employees to overview and self service', () => {
    const groups = visibleNavGroups('Employee');
    expect(groups.map(g => g.label)).toEqual(['Overview', 'Self service']);
    expect(groups.flatMap(g => g.items).map(i => i.route)).toEqual(['/dashboard', '/admin/self']);
  });

  it('shows admin sections to owners', () => {
    const labels = visibleNavGroups('Owner').map(g => g.label);
    expect(labels).toContain('Settings');
    expect(labels).toContain('Administration');
  });

  it('resolves the section and title for the current route', () => {
    expect(findNavTitle('/invoices/new')).toEqual({ section: 'Sales', title: 'New invoice' });
    expect(findNavTitle('/admin/system')).toEqual({ section: 'Administration', title: 'System' });
    expect(findNavTitle('/unknown-page')).toEqual({ section: 'Workspace', title: 'Unknown Page' });
  });

  it('has a route for every navigation link', () => {
    const defined = new Set(collectPaths(routes));
    for (const group of visibleNavGroups('Owner')) {
      for (const item of group.items) {
        expect(defined.has(item.route))
          .withContext(`${group.label} -> ${item.route}`)
          .toBeTrue();
      }
    }
  });

  it('does not nest the public salesman or print routes inside the shell', () => {
    const shell = routes.find((route: Route) => route.children?.some(child => child.path === 'dashboard'));
    const childPaths = (shell?.children ?? []).map(child => child.path);
    expect(childPaths).not.toContain('salesman');
    expect(childPaths).not.toContain('invoices/print');
  });
});
