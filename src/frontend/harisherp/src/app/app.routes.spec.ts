import { routes } from './app.routes';
import { roleGuard } from './core/auth/role.guard';
import { BUSINESS } from './core/navigation/nav.config';

describe('app routes', () => {
  it('protects the invoice print page with the same business roles as invoices', () => {
    const printRoute = routes.find(r => r.path === 'invoices/print');
    expect(printRoute?.canActivate).toContain(roleGuard);
    expect(printRoute?.data?.['roles']).toEqual(BUSINESS);
  });
});
