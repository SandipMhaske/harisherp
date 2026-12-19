import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { roleGuard } from './role.guard';

describe('roleGuard', () => {
  function setup(role: string) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { role } }]
    });
    return TestBed.inject(Router);
  }

  const route = { data: { roles: ['Owner', 'Admin'] } } as any;
  const state = {} as any;

  it('allows a matching role', async () => {
    setup('Admin');
    expect(await TestBed.runInInjectionContext(() => roleGuard(route, state))).toBe(true);
  });

  it('redirects employee to self workspace when the role is not allowed', async () => {
    const router = setup('Employee');
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);

    expect(await TestBed.runInInjectionContext(() => roleGuard(route, state))).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/admin/self']);
  });

  it('redirects manager to sfa when the route is not allowed', async () => {
    const router = setup('Manager');
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);

    expect(await TestBed.runInInjectionContext(() => roleGuard(route, state))).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/sfa']);
  });
});
