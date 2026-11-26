import { provideBrowserGlobalErrorListeners } from '@angular/core';
import type { ApplicationConfig } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { provideServiceWorker, SwRegistrationOptions } from '@angular/service-worker';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { environment } from '../environments/environment';

class ClientServiceWorkerOptions extends SwRegistrationOptions {
  override enabled = environment.production;
  override registrationStrategy = 'registerWhenStable:30000';
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(),
    provideServiceWorker('ngsw-worker.js', new ClientServiceWorkerOptions()),
  ]
};
