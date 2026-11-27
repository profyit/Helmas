import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { describe, beforeEach, afterEach, expect, it, vi } from 'vitest';
import { provideApi } from '@app/api/generated/provide-api';
import { EventStore } from './event-store';
import type { EventSummary } from '@app/api/generated/model/eventSummary';

const event: EventSummary = { id: 'event-one', title: 'Pump', type: 'alarm', status: 'New', priority: 'Normal',
  occurredAtUtc: '2026-11-27T10:00:00Z', receivedAtUtc: '2026-11-27T10:00:01Z', updatedAtUtc: '2026-11-27T10:00:01Z', version: 'AAAA' };

describe('dispatcher event state', () => {
  const notice = vi.fn();
  let http: HttpTestingController;
  let store: EventStore;
  beforeEach(() => {
    notice.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideApi('https://api.tests.localhost'),
      EventStore, { provide: MatSnackBar, useValue: { open: notice } }] });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(EventStore);
  });
  afterEach(() => { http.verify(); });

  it('cancels older snapshots when a live invalidation or page change arrives', () => {
    store.refresh();
    const stale = http.match(() => true);
    expect(stale).toHaveLength(2);
    store.page(25);
    expect(stale.every(request => request.cancelled)).toBe(true);
    http.expectOne(request => request.url.endsWith('/events')).flush({ items: [event], total: 30, skip: 25, take: 25 });
    http.expectOne(request => request.url.endsWith('/notifications')).flush({ items: [], total: 0, skip: 0, take: 25 });
    expect(store.rows()).toEqual([event]);
    expect(store.skip()).toBe(25);
    expect(store.total()).toBe(30);
    expect(store.loading()).toBe(false);
  });

  it('reconciles notifications through the authorized inbox and suppresses duplicate notices', () => {
    const inbox = { id: 'notification-one', eventId: event.id, title: 'New event', message: 'A new field event is available.', kind: 'EventCreated', createdAtUtc: event.receivedAtUtc };
    for (let attempt = 0; attempt < 2; attempt++) {
      store.notification(inbox.id);
      http.expectOne(request => request.url.endsWith('/events')).flush({ items: [event], total: 1, skip: 0, take: 25 });
      http.expectOne(request => request.url.endsWith('/notifications')).flush({ items: [inbox], total: 1, skip: 0, take: 25 });
      expect(notice).toHaveBeenCalledTimes(1);
    }
    expect(store.inbox()).toEqual([inbox]);
  });

  it('clears private data and cancels pending reads when the session ends', () => {
    store.refresh();
    const pending = http.match(() => true);
    store.clear();
    expect(pending.every(request => request.cancelled)).toBe(true);
    expect(store.rows()).toEqual([]);
    expect(store.inbox()).toEqual([]);
    expect(store.loading()).toBe(false);
  });

  it('reports read failures and permits an explicit retry without stale overwrites', () => {
    store.refresh();
    const inbox = http.expectOne(request => request.url.endsWith('/notifications'));
    http.expectOne(request => request.url.endsWith('/events')).flush({}, { status: 503, statusText: 'Unavailable' });
    expect(inbox.cancelled).toBe(true);
    expect(store.error()).toContain('Retry');
    expect(store.loading()).toBe(false);
    store.refresh();
    http.expectOne(request => request.url.endsWith('/events')).flush({ items: [], total: 0, skip: 0, take: 25 });
    http.expectOne(request => request.url.endsWith('/notifications')).flush({ items: [], total: 0, skip: 0, take: 25 });
    expect(store.error()).toBe('');
  });
});
