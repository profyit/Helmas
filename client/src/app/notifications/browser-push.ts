import { inject, Injectable } from '@angular/core';
import { SwPush } from '@angular/service-worker';
import { environment } from '@environments/environment';
import { EMPTY, firstValueFrom, timeout } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class BrowserPush {
  private readonly sw = inject(SwPush, { optional: true });
  readonly changes = this.sw?.pushSubscriptionChanges ?? EMPTY;
  readonly messages = this.sw?.messages ?? EMPTY;
  private owner: { userId: string; endpoint: string } | null = null;
  get enabled(): boolean {
    return this.sw?.isEnabled ?? false;
  }
  async current(): Promise<PushSubscription | null> {
    if (!this.sw?.isEnabled) return null;
    return firstValueFrom(
      this.sw.subscription.pipe(timeout(environment.timing.pushRegistrationTimeoutMs)),
    );
  }
  async request(publicKey: string): Promise<PushSubscription> {
    if (!this.sw?.isEnabled) throw new Error('Push requires the production service worker.');
    return this.sw.requestSubscription({ serverPublicKey: publicKey });
  }
  rememberOwner(userId: string, endpoint: string): void {
    this.owner = { userId, endpoint };
  }
  clearOwner(): void {
    this.owner = null;
  }
  /** Captures this account's known endpoint so delayed cleanup skips a replacement subscription. */
  captureCleanup(userId: string): () => Promise<void> {
    const owner = this.owner?.userId === userId ? this.owner : null;
    return async () => {
      if (!this.sw || !owner) return;
      const current = await this.current();
      if (current?.endpoint === owner.endpoint) await this.sw.unsubscribe();
    };
  }
  async unsubscribeOwned(userId: string): Promise<void> {
    await this.captureCleanup(userId)();
    this.owner = null;
  }
  /** Replaces an existing browser endpoint after explicit enablement encounters an ownership conflict. */
  async replacePreviousSubscription(): Promise<void> {
    if (!this.sw) return;
    await this.sw.unsubscribe();
    this.owner = null;
  }
  /** Matches the server's canonical URL hash without exposing endpoint secrets in list responses. */
  async endpointHash(endpoint: string): Promise<string> {
    const bytes = new TextEncoder().encode(new URL(endpoint).href);
    return Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', bytes)), (value) =>
      value.toString(16).padStart(2, '0'),
    ).join('');
  }
}
