import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AUTH_API, AUTH_CONFIG } from './auth.config';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  return next(req).pipe(
    catchError(err => {
      // Never try to refresh the refresh/login/SSO token calls themselves.
      if (err.status !== 401 || req.url.startsWith(AUTH_API) || req.url.startsWith(AUTH_CONFIG.ssoTokenPath)) return throwError(() => err);
      return auth.refresh().pipe(
        switchMap(() => next(req)),
        catchError(() => {
          auth.logout();
          return throwError(() => err);
        })
      );
    })
  );
};
