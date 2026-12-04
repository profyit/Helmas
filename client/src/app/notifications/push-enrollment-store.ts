import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PushService } from '@app/api/generated/api/push.service';
import type { PushConfiguration } from '@app/api/generated/model/pushConfiguration';
import type { PushSubscriptionView } from '@app/api/generated/model/pushSubscriptionView';
import { AuthService } from '@app/authentication/auth.service';
import { firstValueFrom, Subject, takeUntil } from 'rxjs';
import { BrowserPush } from './browser-push';

@Injectable({ providedIn: 'root' })
export class PushEnrollmentStore {
  private readonly api = inject(PushService);
  private readonly browser = inject(BrowserPush);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private configuration: PushConfiguration | null = null;
  private generation = 0;
  private refreshGeneration = 0;
  private readonly sessionChanged = new Subject<void>();
  private readonly readsChanged = new Subject<void>();
  private readonly enabledState = signal(false);
  private readonly busyState = signal(false);
  private readonly currentState = signal<PushSubscriptionView | null>(null);
  private readonly messageState = signal('');
  readonly enabled = this.enabledState.asReadonly();
  readonly busy = this.busyState.asReadonly();
  readonly current = this.currentState.asReadonly();
  readonly message = this.messageState.asReadonly();
  constructor() {
    this.browser.changes.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((change) => {
      void this.subscriptionChanged(change.oldSubscription);
    });
    effect(() => {
      const status = this.auth.status();
      this.auth.userId();
      untracked(() => {
        this.sessionChanged.next();
        this.readsChanged.next();
        this.refreshGeneration++;
        this.generation++;
        this.busyState.set(false);
        this.configuration = null;
        this.currentState.set(null);
        this.enabledState.set(false);
        this.messageState.set('');
        this.browser.clearOwner();
        if (status === 'authenticated') void this.refresh();
      });
    });
  }
  /** Reads browser and server enrollment without prompting; only the latest session/read may update UI. */
  async refresh(): Promise<void> {
    this.readsChanged.next();
    const read = ++this.refreshGeneration;
    const generation = this.generation;
    try {
      const configuration = await firstValueFrom(
        this.api
          .getPushConfiguration()
          .pipe(
            takeUntil(this.readsChanged),
            takeUntil(this.sessionChanged),
            takeUntilDestroyed(this.destroyRef),
          ),
      );
      if (!this.valid(generation) || read !== this.refreshGeneration) return;
      this.configuration = configuration;
      this.enabledState.set(configuration.enabled && this.browser.enabled);
      if (!configuration.enabled || !this.browser.enabled) {
        this.messageState.set(
          'Web Push is unavailable in this environment. Your inbox remains available.',
        );
        return;
      }
      const native = await this.browser.current();
      if (!this.valid(generation) || read !== this.refreshGeneration) return;
      if (!native) {
        this.currentState.set(null);
        this.messageState.set('Push is disabled for this browser and session.');
        return;
      }
      const hash = await this.browser.endpointHash(native.endpoint);
      const rows = await firstValueFrom(
        this.api
          .listPushSubscriptions()
          .pipe(
            takeUntil(this.readsChanged),
            takeUntil(this.sessionChanged),
            takeUntilDestroyed(this.destroyRef),
          ),
      );
      if (!this.valid(generation) || read !== this.refreshGeneration) return;
      const own = rows.find((value) => value.endpointHash === hash) ?? null;
      this.currentState.set(own);
      if (own) this.browser.rememberOwner(this.auth.userId(), native.endpoint);
      this.messageState.set(
        own?.boundToCurrentSession
          ? 'Push is enabled for this browser and session.'
          : 'Push is disabled for this browser and session.',
      );
    } catch {
      if (this.valid(generation) && read === this.refreshGeneration)
        this.messageState.set(
          'Push status could not be checked. Retry; your inbox remains available.',
        );
    }
  }
  /** Requests permission from a user gesture and binds the endpoint to the current server session. */
  async enable(): Promise<void> {
    const configuration = this.configuration;
    if (this.busy() || !configuration?.enabled || !this.browser.enabled) return;
    const generation = this.generation;
    this.readsChanged.next();
    this.refreshGeneration++;
    this.busyState.set(true);
    this.messageState.set('Requesting browser push permission…');
    try {
      let native = await this.browser.request(configuration.publicKey);
      try {
        await this.enroll(native, generation);
      } catch (error: unknown) {
        if (
          !(error instanceof HttpErrorResponse) ||
          error.status !== 409 ||
          !this.valid(generation)
        )
          throw error;
        // An existing endpoint is never transferred to another account by device ID.
        // This explicit enable gesture replaces the browser subscription instead.
        await this.browser.replacePreviousSubscription();
        native = await this.browser.request(configuration.publicKey);
        await this.enroll(native, generation);
      }
    } catch {
      if (this.valid(generation))
        this.messageState.set(
          'Push permission or enrollment failed. Review browser settings and retry. Your inbox remains available.',
        );
    } finally {
      if (this.valid(generation)) this.busyState.set(false);
    }
  }
  /** Revokes server enrollment first; unsubscribes the browser only when no eligible binding needs it. */
  async disable(): Promise<void> {
    const current = this.current();
    if (!current || this.busy()) return;
    const generation = this.generation;
    this.readsChanged.next();
    this.refreshGeneration++;
    const userId = this.auth.userId();
    this.busyState.set(true);
    let removed = false;
    try {
      const result = await firstValueFrom(
        this.api
          .revokePushSubscription({ id: current.id })
          .pipe(takeUntil(this.sessionChanged), takeUntilDestroyed(this.destroyRef)),
      );
      if (!this.valid(generation)) return;
      this.currentState.set(null);
      removed = true;
      if (result.unsubscribeAllowed) await this.browser.unsubscribeOwned(userId);
      this.messageState.set('Push is disabled for this browser and session.');
    } catch {
      if (this.valid(generation))
        this.messageState.set(
          removed
            ? 'Push was disabled on the server, but browser cleanup failed. Other devices are unchanged.'
            : 'Remote removal is unconfirmed. Retry to check status.',
        );
    } finally {
      if (this.valid(generation)) this.busyState.set(false);
    }
  }
  /** Revokes the known old endpoint after browser rotation; replacement requires explicit enablement. */
  private async subscriptionChanged(previous: PushSubscription | null): Promise<void> {
    const current = this.current();
    const generation = this.generation;
    if (!previous || !current || !this.valid(generation)) return;
    try {
      if (
        (await this.browser.endpointHash(previous.endpoint)) !== current.endpointHash ||
        !this.valid(generation)
      )
        return;
      await firstValueFrom(
        this.api
          .revokePushSubscription({ id: current.id })
          .pipe(takeUntil(this.sessionChanged), takeUntilDestroyed(this.destroyRef)),
      );
      if (!this.valid(generation)) return;
      this.currentState.set(null);
      this.browser.clearOwner();
      this.messageState.set(
        'The browser subscription changed or expired. Enable push again for this session. Your inbox remains available.',
      );
    } catch {
      if (this.valid(generation))
        this.messageState.set(
          'The changed subscription could not be reconciled. Retry push status.',
        );
    }
  }
  /** Records browser ownership only after enrollment succeeds for the still-current session. */
  private async enroll(native: PushSubscription, generation: number): Promise<void> {
    const data = native.toJSON();
    const p256dh = data.keys?.['p256dh'];
    const auth = data.keys?.['auth'];
    if (!p256dh || !auth || !this.valid(generation))
      throw new Error('Push subscription was not completed.');
    const result = await firstValueFrom(
      this.api
        .enrollPushSubscription({
          pushEnrollment: {
            endpoint: native.endpoint,
            p256dh,
            auth,
            deviceId: crypto.randomUUID(),
          },
        })
        .pipe(takeUntil(this.sessionChanged), takeUntilDestroyed(this.destroyRef)),
    );
    if (!this.valid(generation)) return;
    this.browser.rememberOwner(this.auth.userId(), native.endpoint);
    this.currentState.set(result);
    this.messageState.set('Push is enabled for this browser and session.');
  }
  /** Prevents async work from a previous session or destroyed store from updating enrollment state. */
  private valid(generation: number): boolean {
    return (
      generation === this.generation &&
      !this.destroyRef.destroyed &&
      this.auth.status() === 'authenticated'
    );
  }
}
