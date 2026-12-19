import { NavGroup } from '../nav.config';
import { searchPages } from './command-search';

describe('searchPages', () => {
  const groups: NavGroup[] = [
    { label: 'Sales', items: [{ label: 'Invoices', route: '/invoices' }, { label: 'Receipts', route: '/receipts' }] },
    { label: 'Inventory', items: [{ label: 'Products', route: '/products' }] }
  ];

  it('lists pages when the query is empty', () => {
    expect(searchPages(groups, '').length).toBe(3);
  });

  it('matches a page label', () => {
    const found = searchPages(groups, 'prod');
    expect(found.length).toBe(1);
    expect(found[0].route).toBe('/products');
  });

  it('matches the group name', () => {
    const found = searchPages(groups, 'sales');
    expect(found.map(i => i.label)).toEqual(['Invoices', 'Receipts']);
  });

  it('honours the limit', () => {
    expect(searchPages(groups, '', 2).length).toBe(2);
  });
});
