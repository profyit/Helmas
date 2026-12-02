import { inject } from '@angular/core';
import type { CanActivateFn } from '@angular/router';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';
import { initializeAuthentication } from './initialize-authentication';
import { ROLES, type Role } from './roles';

export const dispatcherGuard = roleGuard(ROLES.dispatcher);
export const technicianGuard = roleGuard(ROLES.technician);
/** Signed-in users skip the welcome page and enter their workspace directly. */
export const homeGuard: CanActivateFn = async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await initializeAuthentication();
  return auth.status() === 'authenticated' && auth.homePath() !== '/'
    ? router.parseUrl(auth.homePath())
    : true;
};
function roleGuard(role: Role): CanActivateFn { return async () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  await initializeAuthentication();
  return auth.status() === 'authenticated' && auth.roles().includes(role)
    ? true : router.createUrlTree(['/']);
}; }
