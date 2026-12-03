import type { Routes } from '@angular/router';
import { OAuthStorage, provideOAuthClient } from 'angular-oauth2-oidc';
import { dispatcherGuard, homeGuard, technicianGuard } from './dispatcher.guard';
import { RedirectStorage } from './redirect-storage';
import { AuthenticationShell } from '@app/authentication/authentication-shell/authentication-shell';

export const authenticationRoutes: Routes = [{
  path: '',
  component: AuthenticationShell,
  providers: [provideOAuthClient(), { provide: OAuthStorage, useFactory: () => new RedirectStorage() }],
  children: [
    { path: '', canActivate: [homeGuard] },
    { path: 'notifications', loadComponent: () => import('@app/notifications/notification-landing/notification-landing').then(module => module.NotificationLanding) },
    { path: 'events/:id', loadComponent: () => import('@app/notifications/notification-landing/notification-landing').then(module => module.NotificationLanding) },
    { path: 'dispatcher', canActivate: [dispatcherGuard], loadComponent: () => import('@app/events/event-workspace/event-workspace').then(module => module.EventWorkspace), children: [
      { path: 'events', loadComponent: () => import('@app/events/dispatcher-events/dispatcher-events').then(module => module.DispatcherEvents) },
      { path: 'events/:id', loadComponent: () => import('@app/events/event-detail/event-detail').then(module => module.EventDetail) },
      { path: 'requests', loadComponent: () => import('@app/events/assignment-requests/assignment-requests').then(module => module.AssignmentRequests) },
      { path: 'technicians', loadComponent: () => import('@app/events/technicians/technicians').then(module => module.Technicians) },
      { path: 'inbox', loadComponent: () => import('@app/events/notification-inbox/notification-inbox').then(module => module.NotificationInbox) },
    ] },
    { path: 'technician', canActivate: [technicianGuard], loadComponent: () => import('@app/events/event-workspace/event-workspace').then(module => module.EventWorkspace), children: [
      { path: 'events', loadComponent: () => import('@app/events/technician-events/technician-events').then(module => module.TechnicianEvents) },
      { path: 'events/:id', loadComponent: () => import('@app/events/event-detail/event-detail').then(module => module.EventDetail) },
      { path: 'available', loadComponent: () => import('@app/events/available-events/available-events').then(module => module.AvailableEvents) },
      { path: 'requests', loadComponent: () => import('@app/events/assignment-requests/assignment-requests').then(module => module.AssignmentRequests) },
      { path: 'inbox', loadComponent: () => import('@app/events/notification-inbox/notification-inbox').then(module => module.NotificationInbox) },
    ] },
    { path: 'auth/callback', loadComponent: () => import('@app/authentication/auth-callback/auth-callback').then(module => module.AuthCallback) },
    { path: 'sign-in', loadComponent: () => import('@app/authentication/sign-in/sign-in').then(module => module.SignIn) },
  ],
}];
