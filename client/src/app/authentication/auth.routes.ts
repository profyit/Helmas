import type { Routes } from '@angular/router';
import { OAuthStorage, provideOAuthClient } from 'angular-oauth2-oidc';
import { dispatcherGuard, technicianGuard } from './dispatcher.guard';
import { RedirectStorage } from './redirect-storage';
import { AuthenticationShell } from '@app/authentication/authentication-shell/authentication-shell';

export const authenticationRoutes: Routes = [{
  path: '',
  component: AuthenticationShell,
  providers: [provideOAuthClient(), { provide: OAuthStorage, useFactory: () => new RedirectStorage() }],
  children: [
    { path: 'notifications', loadComponent: () => import('@app/notifications/notification-landing/notification-landing').then(module => module.NotificationLanding) },
    { path: 'dispatcher', canActivate: [dispatcherGuard], loadComponent: () => import('@app/events/event-workspace/event-workspace').then(module => module.EventWorkspace), children: [
      { path: 'events', loadComponent: () => import('@app/events/dispatcher-events/dispatcher-events').then(module => module.DispatcherEvents) },
      { path: 'events/:id', loadComponent: () => import('@app/events/event-detail/event-detail').then(module => module.EventDetail) },
      { path: 'requests', loadComponent: () => import('@app/events/assignment-requests/assignment-requests').then(module => module.AssignmentRequests) },
      { path: 'technicians', loadComponent: () => import('@app/events/technicians/technicians').then(module => module.Technicians) },
    ] },
    { path: 'technician', canActivate: [technicianGuard], loadComponent: () => import('@app/events/event-workspace/event-workspace').then(module => module.EventWorkspace), children: [
      { path: 'events', loadComponent: () => import('@app/events/technician-events/technician-events').then(module => module.TechnicianEvents) },
      { path: 'events/:id', loadComponent: () => import('@app/events/event-detail/event-detail').then(module => module.EventDetail) },
      { path: 'available', loadComponent: () => import('@app/events/available-events/available-events').then(module => module.AvailableEvents) },
      { path: 'requests', loadComponent: () => import('@app/events/assignment-requests/assignment-requests').then(module => module.AssignmentRequests) },
    ] },
    { path: 'auth/callback', loadComponent: () => import('@app/authentication/auth-callback/auth-callback').then(module => module.AuthCallback) },
    { path: 'sign-in', loadComponent: () => import('@app/authentication/sign-in/sign-in').then(module => module.SignIn) },
    { path: 'sign-out', loadComponent: () => import('@app/authentication/sign-out/sign-out').then(module => module.SignOut) },
  ],
}];
