import { signal } from '@angular/core';
import type { Signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { ComponentFixture } from '@angular/core/testing';
import type { PushSubscriptionView } from '@app/api/generated/model/pushSubscriptionView';
import { PushEnrollmentStore } from '@app/notifications/push-enrollment-store';
import type { Mock } from 'vitest';
import { describe, expect, it, vi } from 'vitest';
import { PushPreferences } from './push-preferences';

type StoreStub = {
  message: Signal<string>;
  enabled: Signal<boolean>;
  busy: Signal<boolean>;
  current: Signal<PushSubscriptionView | null>;
  refresh: Mock<() => Promise<void>>;
  enable: Mock<() => Promise<void>>;
  disable: Mock<() => Promise<void>>;
};

const subscription = (boundToCurrentSession: boolean): PushSubscriptionView => ({
  id: '0199b1c4-0000-7000-8000-000000000001',
  deviceId: 'device-1',
  endpointHash: 'hash-1',
  boundToCurrentSession,
});

function stubStore(current: PushSubscriptionView | null, enabled = true): StoreStub {
  return {
    message: signal(
      current
        ? 'Push is enabled for this browser and session.'
        : 'Push is disabled on this browser.',
    ),
    enabled: signal(enabled),
    busy: signal(false),
    current: signal(current),
    refresh: vi.fn(() => Promise.resolve()),
    enable: vi.fn(() => Promise.resolve()),
    disable: vi.fn(() => Promise.resolve()),
  };
}

type View = {
  fixture: ComponentFixture<PushPreferences>;
  store: StoreStub;
  control: () => HTMLButtonElement | null;
  check: () => HTMLButtonElement | null;
};

async function render(store: StoreStub): Promise<View> {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    providers: [{ provide: PushEnrollmentStore, useValue: store }],
  });
  const fixture = TestBed.createComponent(PushPreferences);
  await fixture.whenStable();
  const host: unknown = fixture.nativeElement;
  if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
  return {
    fixture,
    store,
    control: () => host.querySelector<HTMLButtonElement>('button[role="switch"]'),
    check: () => host.querySelector<HTMLButtonElement>('button.push-check'),
  };
}

describe('push preference switch', () => {
  it('is on only while the subscription is bound to the current session', async () => {
    const bound = await render(stubStore(subscription(true)));
    expect(bound.control()?.getAttribute('aria-checked')).toBe('true');
    const unbound = await render(stubStore(subscription(false)));
    expect(unbound.control()?.getAttribute('aria-checked')).toBe('false');
  });

  it('turns push off through the store and follows the settled state', async () => {
    const view = await render(stubStore(subscription(true)));
    view.control()?.click();
    expect(view.store.disable).toHaveBeenCalledTimes(1);
    expect(view.store.enable).not.toHaveBeenCalled();
    // Let the action's cleanup run, then let change detection apply it: the store still reports
    // the subscription, so the reconciled state stays on.
    await Promise.resolve();
    await view.fixture.whenStable();
    expect(view.control()?.getAttribute('aria-checked')).toBe('true');
  });

  it('shows the gesture at once and reverts when the enable action settles unchanged', async () => {
    let settle: () => void = () => undefined;
    const action = new Promise<void>((resolve) => {
      settle = resolve;
    });
    const store = stubStore(null);
    store.enable = vi.fn(() => action);
    const view = await render(store);
    view.control()?.click();
    expect(store.enable).toHaveBeenCalledTimes(1);
    // While the action is outstanding the click is already visible…
    await view.fixture.whenStable();
    expect(view.control()?.getAttribute('aria-checked')).toBe('true');
    settle();
    // Let the outstanding action's cleanup run, then let change detection apply it.
    await Promise.resolve();
    await view.fixture.whenStable();
    expect(view.control()?.getAttribute('aria-checked')).toBe('false');
  });

  it('re-checks status on demand and hides the switch where push is unavailable', async () => {
    const unavailable = await render(stubStore(null, false));
    expect(unavailable.control()).toBeNull();
    const view = await render(stubStore(null));
    view.check()?.click();
    expect(view.store.refresh).toHaveBeenCalledTimes(1);
  });
});
