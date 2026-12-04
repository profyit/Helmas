import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, type ActivatedRouteSnapshot, type RouterStateSnapshot } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from './auth.service';
import { dispatcherGuard, homeGuard, technicianGuard } from './dispatcher.guard';
import { initializeAuthentication } from './initialize-authentication';

vi.mock('./initialize-authentication', () => ({ initializeAuthentication: vi.fn<() => Promise<void>>() }));

describe('workspace authorization guards', () => {
  const status = signal('signed-out');
  const roles = signal<string[]>([]);
  const homePath = signal('/');
  beforeEach(() => {
    status.set('signed-out'); roles.set([]); homePath.set('/');
    vi.mocked(initializeAuthentication).mockReset().mockResolvedValue();
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AuthService, useValue: { status, roles, homePath } }] });
  });
  it.each([
    ['signed-out', [], false, false],
    ['authenticated', ['Dispatcher'], true, false],
    ['authenticated', ['Technician'], false, true],
    ['authenticated', [], false, false],
  ])('checks %s roles %j against both workspaces', async (state, assignedRoles, dispatcher, technician) => {
    status.set(state); roles.set(assignedRoles);
    const route = {} as ActivatedRouteSnapshot;
    const snapshot = {} as RouterStateSnapshot;
    for (const [guard, allowed] of [[dispatcherGuard, dispatcher], [technicianGuard, technician]] as const) {
      const result = await TestBed.runInInjectionContext(() => guard(route, snapshot));
      if (allowed) expect(result).toBe(true);
      else {
        expect(result).not.toBe(true);
        if (typeof result === 'object' && result && 'root' in result)
          expect(TestBed.inject(Router).serializeUrl(result)).toBe('/');
        else throw new Error('Expected a router redirect.');
      }
    }
  });
  it('waits for initialization before deciding the home destination', async () => {
    let settle: () => void = () => undefined;
    vi.mocked(initializeAuthentication).mockReturnValue(new Promise<void>(resolve => { settle = resolve; }));
    const pending = TestBed.runInInjectionContext(() => homeGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
    status.set('authenticated'); homePath.set('/dispatcher/events'); settle();
    const result = await pending;
    if (typeof result !== 'object' || !result || !('root' in result)) throw new Error('Expected home redirect.');
    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/dispatcher/events');
  });
  it('keeps the welcome route available to signed-out or role-less users', async () => {
    for (const state of ['signed-out', 'authenticated']) {
      status.set(state);
      expect(await TestBed.runInInjectionContext(() => homeGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot))).toBe(true);
    }
  });
});
