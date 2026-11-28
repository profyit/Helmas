import { provideHttpClient } from '@angular/common/http';
import type { TestRequest } from '@angular/common/http/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideApi } from '@app/api/generated/provide-api';
import { AuthService } from '@app/authentication/auth.service';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BrowserPush } from './browser-push';
import { PushEnrollmentStore } from './push-enrollment-store';

const native: PushSubscription = {
  endpoint: 'https://fcm.googleapis.com/test-one',
  expirationTime: null,
  options: { applicationServerKey: null, userVisibleOnly: true },
  getKey: () => null,
  unsubscribe: () => Promise.resolve(true),
  toJSON: () => ({
    endpoint: 'https://fcm.googleapis.com/test-one',
    keys: { p256dh: 'browser-public-key', auth: 'browser-auth' },
  }),
};
const own = {
  id: 'one',
  deviceId: 'browser',
  endpointHash: 'owned-hash',
  boundToCurrentSession: true,
};

describe('push enrollment privacy and recovery', () => {
  const status = signal<'authenticated' | 'signed-out'>('authenticated');
  const changes = new Subject<{
    oldSubscription: PushSubscription | null;
    newSubscription: PushSubscription | null;
  }>();
  const browser = {
    enabled: true,
    changes,
    current: vi.fn<() => Promise<PushSubscription | null>>(),
    request: vi.fn<() => Promise<PushSubscription>>(),
    endpointHash: vi.fn<() => Promise<string>>(),
    rememberOwner: vi.fn(),
    clearOwner: vi.fn(),
    replacePreviousSubscription: vi.fn<() => Promise<void>>(),
    unsubscribeOwned: vi.fn<() => Promise<void>>(),
  };
  let http: HttpTestingController;
  let store: PushEnrollmentStore;
  beforeEach(() => {
    status.set('authenticated');
    vi.clearAllMocks();
    browser.current.mockResolvedValue(null);
    browser.request.mockResolvedValue(native);
    browser.endpointHash.mockResolvedValue('owned-hash');
    browser.replacePreviousSubscription.mockResolvedValue();
    browser.unsubscribeOwned.mockResolvedValue();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        { provide: AuthService, useValue: { status, userId: signal('user-one') } },
        { provide: BrowserPush, useValue: browser },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
  });
  async function initialize(owned = false): Promise<void> {
    browser.current.mockResolvedValue(owned ? native : null);
    store = TestBed.inject(PushEnrollmentStore);
    TestBed.tick();
    http
      .expectOne((request) => request.url.endsWith('/push/configuration'))
      .flush({ enabled: true, publicKey: 'vapid-public' });
    if (owned) {
      const request = await pending('/push/subscriptions', 'GET');
      request.flush([own]);
    }
    await vi.waitFor(() => {
      expect(store.enabled()).toBe(true);
      expect(store.message()).not.toBe('');
    });
  }
  async function pending(suffix: string, method = 'POST'): Promise<TestRequest> {
    let value: TestRequest | undefined;
    await vi.waitFor(() => {
      value ??= http.expectOne(
        (request) => request.url.endsWith(suffix) && request.method === method,
      );
    });
    if (!value) throw new Error('Expected push request');
    return value;
  }
  it('waits for an explicit enable gesture before requesting permission and enrollment', async () => {
    await initialize();
    expect(browser.request).not.toHaveBeenCalled();
    const enabled = store.enable();
    const request = await pending('/push/subscriptions');
    expect(request.request.body as unknown).toMatchObject({
      endpoint: native.endpoint,
      p256dh: 'browser-public-key',
      auth: 'browser-auth',
    });
    request.flush(own);
    await enabled;
    expect(store.current()?.boundToCurrentSession).toBe(true);
    expect(browser.rememberOwner).toHaveBeenCalledWith('user-one', native.endpoint);
  });
  it('replaces an endpoint rejected for ownership instead of transferring it by device ID', async () => {
    await initialize();
    const enabled = store.enable();
    (await pending('/push/subscriptions')).flush({}, { status: 409, statusText: 'Conflict' });
    (await pending('/push/subscriptions')).flush(own);
    await enabled;
    expect(browser.replacePreviousSubscription).toHaveBeenCalledOnce();
    expect(browser.request).toHaveBeenCalledTimes(2);
  });
  it('keeps server removal confirmed when browser unsubscribe fails', async () => {
    await initialize(true);
    browser.unsubscribeOwned.mockRejectedValueOnce(new Error('browser failure'));
    const disabled = store.disable();
    (await pending('/push/subscriptions/one', 'DELETE')).flush({ unsubscribeAllowed: true });
    await disabled;
    expect(store.current()).toBeNull();
    expect(store.message()).toContain('disabled on the server');
  });
  it('ignores permission completion after logout and cancels private status requests', async () => {
    await initialize();
    let release: ((value: PushSubscription) => void) | undefined;
    browser.request.mockImplementationOnce(
      () =>
        new Promise<PushSubscription>((resolve) => {
          release = resolve;
        }),
    );
    const enabling = store.enable();
    status.set('signed-out');
    TestBed.tick();
    if (!release) throw new Error('Expected permission request');
    release(native);
    await enabling;
    expect(store.current()).toBeNull();
    expect(store.enabled()).toBe(false);
    expect(store.busy()).toBe(false);
    http.expectNone((request) => request.method === 'POST');
  });
  it('retires an expired subscription and requires a fresh enable gesture', async () => {
    await initialize(true);
    changes.next({ oldSubscription: native, newSubscription: null });
    (await pending('/push/subscriptions/one', 'DELETE')).flush({ unsubscribeAllowed: true });
    await vi.waitFor(() => {
      expect(store.current()).toBeNull();
      expect(store.message()).toContain('changed or expired');
    });
    expect(browser.request).not.toHaveBeenCalled();
  });
});
