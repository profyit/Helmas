import type { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', loadChildren: () => import('@app/authentication/auth.routes').then(module => module.authenticationRoutes) },
];
