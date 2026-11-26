import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { App } from './app';
import { EnvironmentConfiguration } from './infrastructure/config/environment-configuration';
import { SwUpdate } from '@angular/service-worker';
import { EMPTY } from 'rxjs';

describe('Workspace connection', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: SwUpdate, useValue: { isEnabled: false, versionUpdates: EMPTY, unrecoverable: EMPTY } },
        { provide: EnvironmentConfiguration, useValue: { value: { apiBaseUrl: 'https://localhost:5001', production: false } } }],
    });
  });

  it('shows an accessible connection result after a user action', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected an HTML host element.');
    expect(host.querySelector('h1')?.textContent).toContain('Keep every event');
    host.querySelector('button')?.click();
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
    host.querySelector('button')?.click();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('https://localhost:5001/health/live').flush({}, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(host.querySelector('[role="status"]')?.textContent).toContain('unavailable');
    expect(host.querySelector('button')?.disabled).toBe(false);
    http.verify();
  });
});
