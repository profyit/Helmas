import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  MemoryStorage,
  OAuthService,
  OAuthStorage,
  OAuthSuccessEvent,
  provideOAuthClient,
} from 'angular-oauth2-oidc';
import { expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';
import { initializeAuthentication } from './initialize-authentication';
import { environment } from '@environments/environment';

it('shares real OAuth configuration and initialization without resetting discovery endpoints on later navigation', async () => {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideOAuthClient(),
      { provide: OAuthStorage, useClass: MemoryStorage },
    ],
  });
  const oauth = TestBed.inject(OAuthService);
  const configure = vi.spyOn(oauth, 'configure');
  const discovery = vi
    .spyOn(oauth, 'loadDiscoveryDocument')
    .mockResolvedValue(new OAuthSuccessEvent('discovery_document_loaded'));
  const first = TestBed.runInInjectionContext(initializeAuthentication);
  const concurrent = TestBed.runInInjectionContext(initializeAuthentication);
  expect(concurrent).toBe(first);
  await first;
  expect(TestBed.inject(AuthService).status()).toBe('signed-out');
  expect(oauth.issuer).toBe(environment.oidcAuthority);
  expect(oauth.clientId).toBe(environment.oidcClientId);
  expect(oauth.responseType).toBe('code');
  expect(oauth.requireHttps).toBe(true);
  oauth.tokenEndpoint = new URL('connect/token', environment.oidcAuthority).href;
  await TestBed.runInInjectionContext(initializeAuthentication);
  expect(configure).toHaveBeenCalledTimes(1);
  expect(discovery).toHaveBeenCalledTimes(1);
  expect(oauth.tokenEndpoint).toBe(new URL('connect/token', environment.oidcAuthority).href);
  TestBed.inject(HttpTestingController).verify();
});
