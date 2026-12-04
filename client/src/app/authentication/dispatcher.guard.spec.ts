import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { MemoryStorage, OAuthStorage, provideOAuthClient } from 'angular-oauth2-oidc';
import { expect, it } from 'vitest';
import { AuthService } from './auth.service';
import { dispatcherGuard, homeGuard, technicianGuard } from './dispatcher.guard';

it('guards await authentication and enforce real role redirects for signed-out, wrong-role and role-less users', async () => {
  const status = signal('signed-out');
  const roles = signal<string[]>([]);
  const homePath = signal('/');
  let settle: () => void = () => undefined;
  const initialization = new Promise<void>((resolve) => {
    settle = resolve;
  });
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(),
      provideOAuthClient(),
      { provide: OAuthStorage, useClass: MemoryStorage },
      {
        provide: AuthService,
        useValue: { status, roles, homePath, initialize: () => initialization },
      },
    ],
  });
  const router = TestBed.inject(Router);
  const snapshot = router.routerState.snapshot;
  const route = snapshot.root;
  let completed = false;
  const pending = Promise.resolve(
    TestBed.runInInjectionContext(() => homeGuard(route, snapshot)),
  ).then((result) => {
    completed = true;
    return result;
  });
  await Promise.resolve();
  expect(completed).toBe(false);
  status.set('authenticated');
  homePath.set('/dispatcher/events');
  settle();
  const home = await pending;
  if (!(home instanceof UrlTree)) throw new Error('Expected home redirect.');
  expect(router.serializeUrl(home)).toBe('/dispatcher/events');
  const cases: [string, string[], boolean, boolean][] = [
    ['signed-out', [], false, false],
    ['authenticated', ['Dispatcher'], true, false],
    ['authenticated', ['Technician'], false, true],
    ['authenticated', [], false, false],
  ];
  for (const [state, assigned, dispatcher, technician] of cases) {
    status.set(state);
    roles.set(assigned);
    for (const [guard, allowed] of [
      [dispatcherGuard, dispatcher],
      [technicianGuard, technician],
    ] as const) {
      const result = await TestBed.runInInjectionContext(() => guard(route, snapshot));
      if (allowed) expect(result).toBe(true);
      else if (result instanceof UrlTree) expect(router.serializeUrl(result)).toBe('/');
      else throw new Error(`Expected redirect for ${state}/${assigned.join(',')}.`);
    }
  }
  homePath.set('/');
  for (const state of ['signed-out', 'authenticated']) {
    status.set(state);
    expect(await TestBed.runInInjectionContext(() => homeGuard(route, snapshot))).toBe(true);
  }
});
