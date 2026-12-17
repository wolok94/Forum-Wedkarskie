import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { switchMap, throwError, catchError } from 'rxjs';
import { API_URL } from './api';
import { AuthStore } from './auth.store';

const withToken = (req: HttpRequest<unknown>, token: string | null) =>
  token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthStore);
  const isApi = req.url.startsWith(API_URL);
  const isAuthEndpoint = req.url.startsWith(`${API_URL}/api/auth/`);

  // endpointy logowania ustawiają/czytają ciasteczko z refresh tokenem – reszta API go nie potrzebuje
  if (isAuthEndpoint) {
    req = req.clone({ withCredentials: true });
  }

  const token = isApi ? auth.accessToken : null;

  return next(withToken(req, token)).pipe(
    catchError(err => {
      // access token wygasł (żyje 15 min) -> jednorazowo odświeżamy go i ponawiamy żądanie
      if (err instanceof HttpErrorResponse && err.status === 401 && token && !isAuthEndpoint) {
        return auth.refresh().pipe(
          switchMap(ok => (ok ? next(withToken(req, auth.accessToken)) : throwError(() => err)))
        );
      }
      return throwError(() => err);
    })
  );
};
