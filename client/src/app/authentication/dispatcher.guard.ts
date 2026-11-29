import { inject } from '@angular/core';
import type { CanActivateFn } from '@angular/router';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';
import { initializeAuthentication } from './initialize-authentication';
import { ROLES, type Role } from './roles';

export const dispatcherGuard = roleGuard(ROLES.dispatcher);
export const technicianGuard = roleGuard(ROLES.technician);
function roleGuard(role: Role): CanActivateFn { return async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await initializeAuthentication();
  return auth.status() === 'authenticated' && auth.roles().includes(role)
    ? true : router.createUrlTree(['/']);
}; }
