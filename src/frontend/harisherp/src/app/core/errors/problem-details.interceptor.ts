import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

interface ApiProblem {
  title?: string;
  detail?: string;
  correlationId?: string;
  error?: string;
}

export const problemDetailsInterceptor: HttpInterceptorFn = (request, next) =>
  next(request).pipe(
    catchError((error: HttpErrorResponse) => {
      const problem = (error.error ?? {}) as ApiProblem;
      const message = problem.detail || problem.error || problem.title || `Request failed (${error.status})`;
      const correlationId = problem.correlationId ?? error.headers.get('X-Correlation-Id');
      const text = correlationId ? `${message} (${correlationId})` : message;
      return throwError(() => new HttpErrorResponse({
        error: { ...problem, error: text },
        headers: error.headers,
        status: error.status,
        statusText: error.statusText,
        url: error.url ?? undefined
      }));
    })
  );
