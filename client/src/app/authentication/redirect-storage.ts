import { OAuthStorage } from 'angular-oauth2-oidc';

/** OAuthStorage extension: only redirect correlation survives a page navigation. */
export class RedirectStorage extends OAuthStorage {
  private readonly memory = new Map<string, string>();
  private readonly correlationKeys = new Set(['nonce', 'PKCE_verifier']);

  override getItem(key: string): string | null {
    return this.correlationKeys.has(key)
      ? sessionStorage.getItem(`field-events.oidc.${key}`)
      : this.memory.get(key) ?? null;
  }

  override setItem(key: string, value: string): void {
    if (this.correlationKeys.has(key)) sessionStorage.setItem(`field-events.oidc.${key}`, value);
    else this.memory.set(key, value);
  }

  override removeItem(key: string): void {
    if (this.correlationKeys.has(key)) sessionStorage.removeItem(`field-events.oidc.${key}`);
    else this.memory.delete(key);
  }

  clearCorrelation(): void {
    for (const key of this.correlationKeys) this.removeItem(key);
  }
}
