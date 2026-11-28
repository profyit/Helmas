import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from './app';
import { SwUpdate } from '@angular/service-worker';
import { EMPTY } from 'rxjs';
import { provideOAuthClient, OAuthStorage, MemoryStorage } from 'angular-oauth2-oidc';

describe('Workspace connection', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });
  beforeEach(() => {
    vi.stubGlobal('matchMedia', () => Object.assign(new EventTarget(), { matches: false }));
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideOAuthClient(),
        { provide: OAuthStorage, useClass: MemoryStorage },
        {
          provide: SwUpdate,
          useValue: { isEnabled: false, versionUpdates: EMPTY, unrecoverable: EMPTY },
        },
      ],
    });
  });

  it('shows an accessible connection result after a user action', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected an HTML host element.');
    expect(host.querySelector('h1')?.textContent).toContain('Keep every event');
    host.querySelector<HTMLButtonElement>('.connection-card button')?.click();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('https://localhost:5001/health/live').flush({ status: 'alive' });
    await fixture.whenStable();
    expect(host.querySelector('[role="status"]')?.textContent).toContain('Connected');
    http.verify();
  });

  it('shows a safe retry state when the API is unavailable', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected an HTML host element.');
    host.querySelector<HTMLButtonElement>('.connection-card button')?.click();
    const http = TestBed.inject(HttpTestingController);
    http
      .expectOne('https://localhost:5001/health/live')
      .flush({}, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(host.querySelector('[role="status"]')?.textContent).toContain('unavailable');
    expect(host.querySelector<HTMLButtonElement>('.connection-card button')?.disabled).toBe(false);
    http.verify();
  });
});
