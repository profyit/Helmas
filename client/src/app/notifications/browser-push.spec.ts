import { TestBed } from '@angular/core/testing';
import { SwPush } from '@angular/service-worker';
import { BehaviorSubject, EMPTY, Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { environment } from '@environments/environment';
import { BrowserPush } from './browser-push';

describe('browser push ownership and cleanup', () => {
  const original = { endpoint: 'https://push.example/original' } as PushSubscription;
  const replacement = { endpoint: 'https://push.example/replacement' } as PushSubscription;
  let subscription: BehaviorSubject<PushSubscription | null>;
  const unsubscribe = vi.fn<() => Promise<void>>();
  const requestSubscription = vi.fn<() => Promise<PushSubscription>>();
  beforeEach(() => {
    subscription = new BehaviorSubject<PushSubscription | null>(original);
    unsubscribe.mockReset().mockResolvedValue();
    requestSubscription.mockReset().mockResolvedValue(original);
    TestBed.configureTestingModule({
      providers: [
        {
          provide: SwPush,
          useValue: {
            isEnabled: true,
            subscription,
            messages: EMPTY,
            pushSubscriptionChanges: EMPTY,
            unsubscribe,
            requestSubscription,
          },
        },
      ],
    });
  });
  afterEach(() => {
    vi.useRealTimers();
  });
  it('unsubscribes the captured account endpoint after local owner state is cleared', async () => {
    const push = TestBed.inject(BrowserPush);
    push.rememberOwner('first', original.endpoint);
    const cleanup = push.captureCleanup('first');
    push.clearOwner();
    await cleanup();
    expect(unsubscribe).toHaveBeenCalledTimes(1);
  });
  it('leaves a replacement account endpoint intact when old logout cleanup finishes late', async () => {
    const push = TestBed.inject(BrowserPush);
    push.rememberOwner('first', original.endpoint);
    const cleanup = push.captureCleanup('first');
    subscription.next(replacement);
    push.rememberOwner('second', replacement.endpoint);
    await cleanup();
    await push.captureCleanup('first')();
    expect(unsubscribe).not.toHaveBeenCalled();
    await push.unsubscribeOwned('second');
    expect(unsubscribe).toHaveBeenCalledTimes(1);
    await push.captureCleanup('second')();
    expect(unsubscribe).toHaveBeenCalledTimes(1);
  });
  it('requests the supplied VAPID key and replaces only through explicit replacement', async () => {
    const push = TestBed.inject(BrowserPush);
    expect(await push.request('public-key')).toBe(original);
    expect(requestSubscription).toHaveBeenCalledWith({ serverPublicKey: 'public-key' });
    push.rememberOwner('first', original.endpoint);
    await push.replacePreviousSubscription();
    await push.captureCleanup('first')();
    expect(unsubscribe).toHaveBeenCalledTimes(1);
  });
  it('times out a stalled subscription read without unsubscribing anything', async () => {
    vi.useFakeTimers();
    TestBed.overrideProvider(SwPush, {
      useValue: {
        isEnabled: true,
        subscription: new Subject<PushSubscription | null>(),
        unsubscribe,
      },
    });
    const push = TestBed.inject(BrowserPush);
    push.rememberOwner('first', original.endpoint);
    const failed = expect(push.captureCleanup('first')()).rejects.toThrow();
    await vi.advanceTimersByTimeAsync(environment.timing.pushRegistrationTimeoutMs);
    await failed;
    expect(unsubscribe).not.toHaveBeenCalled();
  });
  it('handles missing service workers and hashes canonical endpoints identically', async () => {
    TestBed.overrideProvider(SwPush, { useValue: null });
    const push = TestBed.inject(BrowserPush);
    expect(push.enabled).toBe(false);
    expect(await push.current()).toBeNull();
    await expect(push.request('key')).rejects.toThrow('production service worker');
    expect(await push.endpointHash('https://PUSH.example:443/original')).toBe(
      await push.endpointHash('https://push.example/original'),
    );
  });
});
