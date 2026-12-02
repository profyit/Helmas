import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '@app/authentication/auth.service';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { EventConnection } from './event-connection';

const hub = vi.hoisted(() => ({
  handlers: new Map<string, (message?: unknown) => void>(),
  reconnecting: () => {},
  reconnected: () => {},
  closed: () => {},
  start: vi.fn<() => Promise<void>>(),
  stop: vi.fn<() => Promise<void>>(),
}));
vi.mock('@microsoft/signalr', () => ({
  LogLevel: { None: 6 },
  HubConnectionBuilder: class {
    withUrl(): this {
      return this;
    }
    withAutomaticReconnect(): this {
      return this;
    }
    configureLogging(): this {
      return this;
    }
    build(): typeof hub & {
      on: (name: string, handler: (message?: unknown) => void) => void;
      onreconnecting: (handler: () => void) => void;
      onreconnected: (handler: () => void) => void;
      onclose: (handler: () => void) => void;
    } {
      return Object.assign(hub, {
        on: (name: string, handler: (message?: unknown) => void) => {
          hub.handlers.set(name, handler);
        },
        onreconnecting: (handler: () => void) => {
          hub.reconnecting = handler;
        },
        onreconnected: (handler: () => void) => {
          hub.reconnected = handler;
        },
        onclose: (handler: () => void) => {
          hub.closed = handler;
        },
      });
    }
  },
}));

describe('live connection lifecycle', () => {
  const status = signal('authenticated');
  beforeEach(() => {
    vi.useFakeTimers();
    hub.handlers.clear();
    hub.start.mockReset().mockResolvedValue();
    hub.stop.mockReset().mockResolvedValue();
    status.set('authenticated');
    TestBed.configureTestingModule({
      providers: [
        EventConnection,
        { provide: AuthService, useValue: { status, token: () => Promise.resolve('test-token') } },
      ],
    });
  });
  afterEach(() => {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });
  it('registers listeners before start and refreshes on initial recovery, reconnect and focus', async () => {
    hub.start.mockRejectedValueOnce(new Error('Offline'));
    const live = TestBed.inject(EventConnection);
    TestBed.tick();
    const changed = vi.fn();
    live.changes.subscribe(changed);
    expect(hub.handlers.has('EventInvalidated')).toBe(true);
    live.start();
    await vi.advanceTimersByTimeAsync(2000);
    expect(hub.start).toHaveBeenCalledTimes(2);
    expect(live.status()).toBe('Live updates connected');
    expect(changed).toHaveBeenCalledTimes(1);
    hub.reconnecting();
    expect(live.status()).toContain('Reconnecting');
    hub.reconnected();
    window.dispatchEvent(new Event('focus'));
    expect(changed).toHaveBeenCalledTimes(3);
  });
  it('ignores malformed notification hints and cancels private state/retries on logout and teardown', async () => {
    const live = TestBed.inject(EventConnection);
    TestBed.tick();
    const notices = vi.fn();
    const ended = vi.fn();
    const changed = vi.fn();
    live.notifications.subscribe(notices);
    live.ended.subscribe(ended);
    live.changes.subscribe(changed);
    hub.handlers.get('NotificationReceived')?.({ privateData: 'invalid' });
    expect(notices).not.toHaveBeenCalled();
    hub.handlers.get('NotificationReceived')?.({ id: 'notice-id' });
    expect(notices).toHaveBeenCalledWith('notice-id');
    hub.closed();
    status.set('signed-out');
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(10000);
    // The session started once on authentication; logout must not restart it.
    expect(hub.start).toHaveBeenCalledTimes(1);
    expect(ended).toHaveBeenCalledTimes(1);
    changed.mockClear();
    window.dispatchEvent(new Event('focus'));
    expect(changed).not.toHaveBeenCalled();
    expect(hub.stop).toHaveBeenCalled();
  });
});
