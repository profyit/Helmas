import type { Routes } from '@angular/router';
import { OAuthStorage, provideOAuthClient } from 'angular-oauth2-oidc';
import { RedirectStorage } from './redirect-storage';
import { AuthenticationShell } from '@app/authentication/authentication-shell/authentication-shell';

export const authenticationRoutes: Routes = [{
  path: '',
  component: AuthenticationShell,
  providers: [provideOAuthClient(), { provide: OAuthStorage, useFactory: () => new RedirectStorage() }],
  children: [
    { path: 'auth/callback', loadComponent: () => import('@app/authentication/auth-callback/auth-callback').then(module => module.AuthCallback) },
    { path: 'sign-in', loadComponent: () => import('@app/authentication/sign-in/sign-in').then(module => module.SignIn) },
    { path: 'sign-out', loadComponent: () => import('@app/authentication/sign-out/sign-out').then(module => module.SignOut) },
  ],
}];
