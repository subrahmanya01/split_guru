import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const token = auth.accessToken();

  const resolvedUrl =
    req.url.startsWith('/api') && environment.apiBaseUrl
      ? `${environment.apiBaseUrl.replace(/\/+$/, '')}${req.url}`
      : req.url;

  const baseReq = resolvedUrl !== req.url ? req.clone({ url: resolvedUrl }) : req;

  const isAuthEndpoint =
    resolvedUrl.includes('/api/auth/login') ||
    resolvedUrl.includes('/api/auth/register') ||
    resolvedUrl.includes('/api/auth/refresh') ||
    resolvedUrl.includes('/api/auth/forgot-password') ||
    resolvedUrl.includes('/api/auth/reset-password');

  const authReq =
    token && !isAuthEndpoint
      ? baseReq.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : baseReq;

  return next(authReq).pipe(
    catchError((err: HttpErrorResponse) => {
      if (err.status === 401 && !isAuthEndpoint && auth.getRefreshToken()) {
        return auth.refresh().pipe(
          switchMap((res) => {
            const retried = baseReq.clone({
              setHeaders: { Authorization: `Bearer ${res.accessToken}` },
            });
            return next(retried);
          }),
          catchError((refreshErr) => {
            auth.clearSession();
            return throwError(() => refreshErr);
          })
        );
      }
      return throwError(() => err);
    })
  );
};
