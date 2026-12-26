import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, throwError } from 'rxjs';
import type { Problem } from './models';

/** HTTP statuses a caller explains itself; the interceptor shows no snackbar for them. */
export const HANDLED_STATUSES = new HttpContextToken<readonly number[]>(() => []);

/** One line for a failed request: problem details (title, detail, field errors), or a network message. */
export function problemMessage(error: HttpErrorResponse): string {
  if (error.status === 0) return 'The API is not reachable.';
  const body = error.error as Problem | string | null;
  if (body && typeof body === 'object') {
    const fieldErrors = Object.entries(body.errors ?? {}).map(([field, msgs]) => `${field}: ${msgs.join(', ')}`);
    const parts = [body.title, body.detail, ...fieldErrors].filter((p): p is string => !!p);
    if (parts.length) return parts.join(' — ');
  }
  return `Request failed (${error.status} ${error.statusText})`.trim();
}

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const snackBar = inject(MatSnackBar);
  return next(req).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && !req.context.get(HANDLED_STATUSES).includes(error.status)) {
        snackBar.open(problemMessage(error), 'Close', { duration: 8000 });
      }
      return throwError(() => error);
    }),
  );
};
