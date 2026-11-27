import type { Routes } from '@angular/router';
import { OAuthStorage, provideOAuthClient } from 'angular-oauth2-oidc';
import { RedirectStorage } from './redirect-storage';
import { AuthenticationShell } from './authentication-shell/authentication-shell';

export const authenticationRoutes: Routes = [{
  path: '',
  component: AuthenticationShell,
  providers: [provideOAuthClient(), { provide: OAuthStorage, useFactory: () => new RedirectStorage() }],
  children: [
    { path: 'auth/callback', loadComponent: () => import('./auth-callback/auth-callback').then(module => module.AuthCallback) },
    { path: 'sign-in', loadComponent: () => import('./sign-in/sign-in').then(module => module.SignIn) },
    { path: 'sign-out', loadComponent: () => import('./sign-out/sign-out').then(module => module.SignOut) },
  ],
}];
