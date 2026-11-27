import { inject } from '@angular/core';
import type { CanActivateFn } from '@angular/router';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';
import { initializeAuthentication } from './initialize-authentication';

export const dispatcherGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await initializeAuthentication();
  return auth.status() === 'authenticated' && auth.roles().includes('Dispatcher')
    ? true : router.createUrlTree(['/']);
};
