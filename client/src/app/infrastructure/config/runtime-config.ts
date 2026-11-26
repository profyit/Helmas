import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

export interface RuntimeConfig { readonly apiBaseUrl: string; }

export function parseRuntimeConfig(value: unknown): RuntimeConfig {
  if (typeof value !== 'object' || value === null || !('apiBaseUrl' in value)
    || typeof value.apiBaseUrl !== 'string') {
    throw new Error('Workspace configuration requires an API address.');
  }
  const address = new URL(value.apiBaseUrl);
  if (address.protocol !== 'https:' || address.username || address.password
    || address.search || address.hash || address.pathname !== '/' || value.apiBaseUrl.endsWith('/')) {
    throw new Error('Workspace API address must be an HTTPS origin.');
  }
  return { apiBaseUrl: address.origin };
}

@Injectable({ providedIn: 'root' })
export class RuntimeConfiguration {
  private readonly http = inject(HttpClient);
  private configuration: RuntimeConfig | undefined;

  async load(): Promise<void> {
    this.configuration = parseRuntimeConfig(await firstValueFrom(this.http.get<unknown>('/runtime-config.json')));
  }

  get value(): RuntimeConfig {
    if (!this.configuration) throw new Error('Workspace configuration is not initialized.');
    return this.configuration;
  }
}
