import { DestroyRef, effect, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService } from '@app/authentication/auth.service';
import { environment } from '@environments/environment';
import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { fromEvent, Subject } from 'rxjs';

/** One session-owned SignalR client; DI can replace only the transport boundary in tests. */
export const EVENT_HUB_CONNECTION = new InjectionToken<HubConnection>('EventHubConnection', {
  providedIn: 'root',
  factory: () => {
    const auth = inject(AuthService);
    return new HubConnectionBuilder()
      .withUrl(environment.hubUrl, { accessTokenFactory: () => auth.token() })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.None)
      .build();
  },
});

@Injectable({ providedIn: 'root' })
export class EventConnection {
  private readonly auth = inject(AuthService);
  private readonly changed = new Subject<void>();
  private readonly notices = new Subject<string>();
  private readonly reset = new Subject<void>();
  readonly changes = this.changed.asObservable();
  readonly notifications = this.notices.asObservable();
  readonly ended = this.reset.asObservable();
  private readonly destroyRef = inject(DestroyRef);
  private readonly state = signal('Connecting live updates…');
  private retryTimer: ReturnType<typeof setTimeout> | undefined;
  private started = false;
  private stopped = false;
  private readonly connection = inject(EVENT_HUB_CONNECTION);
  readonly status = this.state.asReadonly();

  constructor() {
    fromEvent(window, 'focus')
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (!this.stopped && this.auth.status() === 'authenticated') this.changed.next();
      });
    // The header owns the connection indicator, so the lifecycle follows the session
    // wherever the user is instead of only while a workspace page is mounted.
    effect(() => {
      if (this.auth.status() === 'authenticated') this.start();
      else this.endSession();
    });
    this.connection.on('PresenceChanged', () => {
      this.changed.next();
    });
    this.connection.on('EventInvalidated', () => {
      this.changed.next();
    });
    this.connection.on('NotificationReceived', (message: unknown) => {
      if (
        message &&
        typeof message === 'object' &&
        'id' in message &&
        typeof message.id === 'string'
      ) {
        this.notices.next(message.id);
        this.changed.next();
      }
    });
    this.connection.onreconnecting(() => {
      this.state.set('Reconnecting live updates…');
    });
    this.connection.onreconnected(() => {
      this.connected();
    });
    this.connection.onclose(() => {
      this.scheduleRetry();
    });
    this.destroyRef.onDestroy(() => {
      this.stopped = true;
      clearTimeout(this.retryTimer);
      void this.connection.stop();
    });
  }

  invalidate(): void {
    this.changed.next();
  }
  start(): void {
    if (this.started) return;
    this.started = true;
    this.stopped = false;
    void this.connect();
  }
  /** Stops reconnect attempts and tells workspace stores to discard session-owned pending state. */
  private endSession(): void {
    const wasStarted = this.started;
    this.started = false;
    this.stopped = true;
    clearTimeout(this.retryTimer);
    this.state.set('Sign in to receive live updates.');
    if (wasStarted) {
      this.reset.next();
      void this.connection.stop();
    }
  }
  private async connect(): Promise<void> {
    try {
      await this.connection.start();
      if (this.stopped) {
        await this.connection.stop();
        return;
      }
      this.connected();
    } catch {
      this.scheduleRetry();
    }
  }
  /** Refreshes authoritative snapshots after connecting because invalidations may have been missed. */
  private connected(): void {
    this.state.set('Live updates connected');
    this.changed.next();
  }
  /** Retries failed starts and closed connections beyond SignalR's automatic reconnect cycle. */
  private scheduleRetry(): void {
    if (this.stopped) return;
    this.state.set('Live updates unavailable. Reconnecting…');
    clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => {
      void this.connect();
    }, environment.timing.liveReconnectDelayMs);
  }
}
