import { DestroyRef, effect, inject, Injectable, signal } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { AuthService } from '@app/authentication/auth.service';
import { environment } from '@environments/environment';
import { EventStore } from './event-store';

@Injectable()
export class EventConnection {
  private readonly auth = inject(AuthService);
  private readonly store = inject(EventStore);
  private readonly destroyRef = inject(DestroyRef);
  private readonly state = signal('Connecting live updates…');
  private readonly retryDelayMs = 2000;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;
  private stopped = false;
  private readonly connection = new HubConnectionBuilder()
    .withUrl(environment.hubUrl, { accessTokenFactory: () => this.auth.token() })
    .withAutomaticReconnect().configureLogging(LogLevel.None).build();
  readonly status = this.state.asReadonly();

  constructor() {
    effect(() => {
      if (this.auth.status() !== 'authenticated') {
        this.stopped = true;
        clearTimeout(this.retryTimer);
        this.store.clear();
        this.state.set('Sign in to receive live updates.');
        void this.connection.stop();
      }
    });
    this.connection.on('EventInvalidated', () => { this.store.refresh(); });
    this.connection.on('NotificationReceived', (message: unknown) => {
      if (message && typeof message === 'object' && 'id' in message && typeof message.id === 'string')
        this.store.notification(message.id);
    });
    this.connection.onreconnecting(() => { this.state.set('Reconnecting live updates…'); });
    this.connection.onreconnected(() => { this.connected(); });
    this.connection.onclose(() => { this.scheduleRetry(); });
    this.destroyRef.onDestroy(() => {
      this.stopped = true;
      clearTimeout(this.retryTimer);
      void this.connection.stop();
    });
  }

  start(): void { void this.connect(); }
  private async connect(): Promise<void> {
    try {
      await this.connection.start();
      if (this.stopped) { await this.connection.stop(); return; }
      this.connected();
    }
    catch { this.scheduleRetry(); }
  }
  private connected(): void { this.state.set('Live updates connected'); this.store.refresh(); }
  private scheduleRetry(): void {
    if (this.stopped) return;
    this.state.set('Live updates unavailable. Reconnecting…');
    clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => { void this.connect(); }, this.retryDelayMs);
  }
}
