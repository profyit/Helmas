import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MemoryStorage, OAuthService, OAuthStorage, OAuthSuccessEvent, provideOAuthClient } from 'angular-oauth2-oidc';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';

describe('authentication renewal', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideOAuthClient(),
      { provide: OAuthStorage, useClass: MemoryStorage }] });
  });

  it('serializes concurrent renewal and clears a failed session', async () => {
    const oauth = TestBed.inject(OAuthService);
    const auth = TestBed.inject(AuthService);
    const storage = TestBed.inject(OAuthStorage);
    vi.spyOn(oauth, 'loadDiscoveryDocument').mockResolvedValue(new OAuthSuccessEvent('discovery_document_loaded'));
    await auth.initialize(oauth, storage);
    let complete: (() => void) | undefined;
    const gate = new Promise<void>(resolve => { complete = resolve; });
    const refresh = vi.spyOn(oauth, 'refreshToken').mockImplementation(async () => {
      await gate;
      storage.setItem('access_token', 'renewed-access-token');
      return { access_token: 'renewed-access-token', id_token: '', refresh_token: 'rotated-refresh-token',
        token_type: 'Bearer', expires_in: 600, scope: 'events.api' };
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
});
