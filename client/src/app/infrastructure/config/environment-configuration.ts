import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
import type { ClientEnvironment } from '../../../environments/environment.model';

export function validateEnvironment(value: unknown): ClientEnvironment {
  if (typeof value !== 'object' || value === null || !('apiBaseUrl' in value)
    || typeof value.apiBaseUrl !== 'string' || !('production' in value)
    || typeof value.production !== 'boolean') {
    throw new Error('Workspace environment requires an API address and production flag.');
  }
  const address = new URL(value.apiBaseUrl);
  if (address.protocol !== 'https:' || address.username || address.password
    || address.search || address.hash || address.pathname !== '/' || value.apiBaseUrl.endsWith('/')) {
    throw new Error('Workspace API address must be an HTTPS origin.');
  }
  return { apiBaseUrl: address.origin, production: value.production };
}

@Injectable({ providedIn: 'root' })
export class EnvironmentConfiguration {
  readonly value = validateEnvironment(environment);
}
