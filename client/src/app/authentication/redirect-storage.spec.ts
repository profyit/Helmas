import { beforeEach, describe, expect, it } from 'vitest';
import { RedirectStorage } from './redirect-storage';

describe('OIDC redirect storage', () => {
  beforeEach(() => { sessionStorage.clear(); localStorage.clear(); });

  it('keeps tokens and claims in memory while persisting only redirect correlation', () => {
    const storage = new RedirectStorage();
    storage.setItem('nonce', 'correlation-nonce');
    storage.setItem('PKCE_verifier', 'correlation-verifier');
    for (const key of ['access_token', 'refresh_token', 'id_token', 'id_token_claims_obj']) storage.setItem(key, 'private-value');
    expect(Object.keys(sessionStorage).sort()).toEqual(['field-events.oidc.PKCE_verifier', 'field-events.oidc.nonce']);
    expect(Object.keys(localStorage)).toEqual([]);
    expect(storage.getItem('access_token')).toBe('private-value');
    expect(new RedirectStorage().getItem('access_token')).toBeNull();
    expect(new RedirectStorage().getItem('nonce')).toBe('correlation-nonce');
    storage.removeItem('nonce');
    storage.removeItem('PKCE_verifier');
    expect(Object.keys(sessionStorage)).toEqual([]);
  });
});
