import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideApi } from '@app/api/generated/provide-api';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { AuthService } from '@app/authentication/auth.service';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { Subject } from 'rxjs';
import { EventConnection } from './event-connection';
import { EventStore } from './event-store';

describe('role-aware event state', () => {
  const changes = new Subject<void>();
  const ended = new Subject<void>();
  let http: HttpTestingController;
  let store: EventStore;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        EventStore,
        { provide: EventConnection, useValue: { changes, ended } },
        { provide: AuthService, useValue: { roles: signal(['Dispatcher']) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(EventStore);
  });
  afterEach(() => {
    http.verify();
  });
  function flush(total = 30): void {
    http
      .expectOne((request) => request.url.endsWith('/events'))
      .flush({ items: [], total, skip: 25, take: 25 });
    http
      .expectOne((request) => request.url.endsWith('/summary'))
      .flush({ total, asOfUtc: '2026-11-27T10:00:00Z' });
  }
  it('loads every state in the server default order until the form narrows the request', () => {
    store.refresh();
    const page = http.expectOne((request) => request.url.endsWith('/events'));
    const summary = http.expectOne((request) => request.url.endsWith('/summary'));
    expect(page.request.params.has('Status')).toBe(false);
    expect(page.request.params.has('Sort')).toBe(false);
    expect(summary.request.params.has('Status')).toBe(false);
    page.flush({ items: [], total: 0, skip: 0, take: 25 });
    summary.flush({ total: 0, asOfUtc: '2026-11-27T10:00:00Z' });
  });
  it('cancels older pages and refreshes server aggregates using identical filters', () => {
    store.refresh();
    const stale = http.match(() => true);
    store.filter({ priority: EventPriority.Critical, search: 'Pump' });
    expect(stale).toHaveLength(2);
    expect(stale.every((request) => request.cancelled)).toBe(true);
    const filtered = http.match(
      (request) =>
        request.params.get('Priority') === String(EventPriority.Critical) &&
        request.params.get('Search') === 'Pump',
    );
    expect(filtered).toHaveLength(2);
    for (const request of filtered)
      request.flush(
        request.request.url.endsWith('/summary') ? { total: 40 } : { items: [], total: 40 },
      );
    store.page(25);
    flush(40);
    expect(store.skip()).toBe(25);
    expect(store.total()).toBe(40);
    expect(store.summary()?.total).toBe(40);
  });
  it('clears private data and cancels reads when the session ends', () => {
    store.refresh();
    const pending = http.match(() => true);
    store.clear();
    expect(pending.every((request) => request.cancelled)).toBe(true);
    expect(store.rows()).toEqual([]);
    expect(store.summary()).toBeNull();
    expect(store.loading()).toBe(false);
  });
  it('reconciles live invalidations during a snapshot and cancels outstanding reads on logout', () => {
    store.refresh();
    const snapshot = http.match(() => true);
    changes.next();
    expect(snapshot.every((request) => request.cancelled)).toBe(true);
    flush(42);
    expect(store.total()).toBe(42);
    changes.next();
    const reconnect = http.match(() => true);
    ended.next();
    expect(reconnect.every((request) => request.cancelled)).toBe(true);
    expect(store.total()).toBe(0);
    expect(store.rows()).toEqual([]);
  });
  it('reports failures and retries without allowing stale responses', () => {
    store.refresh();
    const summary = http.expectOne((request) => request.url.endsWith('/summary'));
    http
      .expectOne((request) => request.url.endsWith('/events'))
      .flush({}, { status: 503, statusText: 'Unavailable' });
    expect(summary.cancelled).toBe(true);
    expect(store.error()).toContain('Retry');
    store.refresh();
    flush();
    expect(store.error()).toBe('');
  });
});
