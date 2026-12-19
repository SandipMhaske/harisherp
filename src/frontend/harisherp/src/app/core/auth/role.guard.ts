import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

function homeForRole(role: string): string {
  const r = role.trim().toLowerCase();
  if (r === 'manager') return '/sfa';
  if (r === 'salesman' || r === 'employee' || r === 'delivery') return '/admin/self';
  return '/dashboard';
}

/** Route-level role check: sidebar hiding alone never enforced access. */
export const roleGuard: CanActivateFn = route => {
  const allowed: string[] = route.data?.['roles'] ?? [];
  if (!allowed.length) return true;
  const auth = inject(AuthService);
  const router = inject(Router);
  const role = (auth.role || '').trim().toLowerCase();
  if (allowed.some(r => r.toLowerCase() === role)) return true;
  router.navigate([homeForRole(role)]);
  return false;
};
