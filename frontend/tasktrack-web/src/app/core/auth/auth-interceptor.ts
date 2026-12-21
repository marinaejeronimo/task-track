import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth-service';

const API_PREFIX = '/api/';

/** Here a 401 means wrong credentials, not a rejected token. */
const CREDENTIAL_URLS = ['/api/auth/login', '/api/auth/register'];

/** Sends the token to the API and logs out when the API no longer accepts it. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith(API_PREFIX) || CREDENTIAL_URLS.includes(request.url)) {
    return next(request);
  }

  const authService = inject(AuthService);
  const token = authService.getToken();
  const authorized = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  return next(authorized).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        // A late answer to an old token says nothing about the token that replaced it.
        const currentToken = authService.getToken();
        if (currentToken === null || currentToken === token) {
          authService.logout();
        }
      }

      return throwError(() => error);
    }),
  );
};
