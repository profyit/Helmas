import type { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { from, switchMap } from 'rxjs';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const target = new URL(request.url, location.origin);
  const api = new URL(environment.apiBaseUrl);
  if (target.origin !== api.origin || !target.pathname.startsWith('/api/')) return next(request);
  return from(inject(AuthService).token()).pipe(switchMap(token =>
    next(token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request)));
};
