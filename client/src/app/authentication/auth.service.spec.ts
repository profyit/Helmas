import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BrowserPush } from '@app/notifications/browser-push';
import {
  MemoryStorage,
  OAuthService,
  OAuthStorage,
  OAuthSuccessEvent,
  provideOAuthClient,
} from 'angular-oauth2-oidc';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';

describe('authentication renewal', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideOAuthClient(),
        { provide: OAuthStorage, useClass: MemoryStorage },
      ],
    });
  });

  it('serializes concurrent renewal and clears a failed session', async () => {
    const oauth = TestBed.inject(OAuthService);
    const auth = TestBed.inject(AuthService);
    const storage = TestBed.inject(OAuthStorage);
    vi.spyOn(oauth, 'loadDiscoveryDocument').mockResolvedValue(
      new OAuthSuccessEvent('discovery_document_loaded'),
    );
    await auth.initialize(oauth, storage);
    let complete: (() => void) | undefined;
    const gate = new Promise<void>((resolve) => {
      complete = resolve;
    });
    const refresh = vi.spyOn(oauth, 'refreshToken').mockImplementation(async () => {
      await gate;
      storage.setItem('access_token', 'renewed-access-token');
      return {
        access_token: 'renewed-access-token',
        id_token: '',
        refresh_token: 'rotated-refresh-token',
        token_type: 'Bearer',
        expires_in: 600,
        scope: 'events.api',
      };
    });
    const first = auth.renew();
    const second = auth.renew();
    expect(refresh).toHaveBeenCalledTimes(1);
    if (!complete) throw new Error('Expected a pending renewal.');
    complete();
    expect(await first).toBe('renewed-access-token');
    expect(await second).toBe('renewed-access-token');
    refresh.mockRejectedValueOnce(new Error('issuer unavailable'));
    await expect(auth.renew()).rejects.toThrow('Authentication renewal failed.');
    expect(auth.status()).toBe('error');
    expect(storage.getItem('access_token')).toBeFalsy();
  });
  it('reports offline logout as unconfirmed and still clears local credentials', async () => {
    const oauth = TestBed.inject(OAuthService);
    const auth = TestBed.inject(AuthService);
    const storage = TestBed.inject(OAuthStorage);
    vi.spyOn(oauth, 'loadDiscoveryDocument').mockResolvedValue(
      new OAuthSuccessEvent('discovery_document_loaded'),
    );
    await auth.initialize(oauth, storage);
    const localLogout = vi.spyOn(oauth, 'logOut').mockImplementation(() => undefined);
    const operation = auth.logout();
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url.endsWith('/auth/logout'))
      .error(new ProgressEvent('offline'));
    await operation;
    expect(auth.status()).toBe('signed-out');
    expect(auth.message()).toContain('unconfirmed');
    expect(localLogout).toHaveBeenCalledWith(true);
  });
  it('finishes remote logout even when browser push cleanup fails', async () => {
    const oauth = TestBed.inject(OAuthService);
    const auth = TestBed.inject(AuthService);
    const storage = TestBed.inject(OAuthStorage);
    vi.spyOn(oauth, 'loadDiscoveryDocument').mockResolvedValue(
      new OAuthSuccessEvent('discovery_document_loaded'),
    );
    await auth.initialize(oauth, storage);
    const cleanup = vi
      .fn<() => Promise<void>>()
      .mockRejectedValueOnce(new Error('unsubscribe failed'));
    vi.spyOn(TestBed.inject(BrowserPush), 'captureCleanup').mockReturnValue(cleanup);
    const redirect = vi.spyOn(oauth, 'logOut').mockImplementation(() => undefined);
    const http = TestBed.inject(HttpTestingController);
    const operation = auth.logout();
    http
      .expectOne((request) => request.url.endsWith('/auth/logout'))
      .flush(null, {
        status: 204,
        statusText: 'No Content',
        headers: { 'X-Push-Unsubscribe-Allowed': 'true' },
      });
    // The identity session ends through the antiforgery-protected POST the old
    // confirmation page used, so the local token cleanup never redirects.
    await new Promise<void>((resolve) => {
      setTimeout(resolve, 0);
    });
    http
      .expectOne((request) => request.url.endsWith('/account/antiforgery'))
      .flush({ requestToken: 'request-token' });
    await new Promise<void>((resolve) => {
      setTimeout(resolve, 0);
    });
    const identity = http.expectOne((request) => request.url.endsWith('/connect/logout'));
    expect(identity.request.headers.get('X-CSRF-TOKEN')).toBe('request-token');
    expect(identity.request.withCredentials).toBe(true);
    identity.flush('');
    await operation;
    expect(cleanup).toHaveBeenCalledOnce();
    expect(redirect).toHaveBeenCalledWith(true);
    expect(auth.status()).toBe('signed-out');
    expect(auth.message()).toBe('Signed out.');
  });
});
