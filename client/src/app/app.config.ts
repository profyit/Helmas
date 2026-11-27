import { provideBrowserGlobalErrorListeners } from '@angular/core';
import type { ApplicationConfig } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { authInterceptor } from '@app/authentication/auth.interceptor';
import { provideServiceWorker, SwRegistrationOptions } from '@angular/service-worker';
import { provideRouter } from '@angular/router';
import { provideApi } from '@app/api/generated/provide-api';
import { routes } from './app.routes';
import { environment } from '@environments/environment';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideApi(environment.apiBaseUrl),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideServiceWorker('ngsw-worker.js'),
    { provide: SwRegistrationOptions, useFactory: () => ({ enabled: environment.production }) },
  ]
};
