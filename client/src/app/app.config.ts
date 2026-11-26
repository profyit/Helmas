import { inject, isDevMode, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import type { ApplicationConfig } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { provideServiceWorker, SwRegistrationOptions } from '@angular/service-worker';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { RuntimeConfiguration } from './infrastructure/config/runtime-config';

class ClientServiceWorkerOptions extends SwRegistrationOptions {
  override enabled = !isDevMode();
  override registrationStrategy = 'registerWhenStable:30000';
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(),
    provideAppInitializer(() => inject(RuntimeConfiguration).load()),
    provideServiceWorker('ngsw-worker.js', new ClientServiceWorkerOptions()),
  ]
};
