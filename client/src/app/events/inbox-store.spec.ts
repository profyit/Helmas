import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideApi } from '@app/api/generated/provide-api';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { EventConnection } from './event-connection';
import { InboxStore } from './inbox-store';

describe('authorized notification inbox', () => {
  const notifications = new Subject<string>();
  const changes = new Subject<void>();
  const ended = new Subject<void>();
  const notice = vi.fn();
  let http: HttpTestingController;
  let store: InboxStore;
  beforeEach(() => {
    notice.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        InboxStore,
        { provide: EventConnection, useValue: { notifications, changes, ended } },
        { provide: MatSnackBar, useValue: { open: notice } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(InboxStore);
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [], total: 0 });
  });
  afterEach(() => {
    http.verify();
  });
  it('shows only authorized fetched messages and suppresses duplicate deliveries', () => {
    for (let i = 0; i < 2; i++) {
      notifications.next('one');
      http
        .expectOne((request) => request.url.endsWith('/notifications'))
        .flush({ items: [{ id: 'one', message: 'Safe update' }], total: 1 });
    }
    expect(notice).toHaveBeenCalledTimes(1);
    expect(notice).toHaveBeenCalledWith('Safe update', 'Dismiss');
    ended.next();
    expect(store.items()).toEqual([]);
    expect(store.total()).toBe(0);
  });
  it('cancels pending reads on logout and never displays unfetched notice payloads', () => {
    notifications.next('unknown');
    const request = http.expectOne((value) => value.url.endsWith('/notifications'));
    ended.next();
    expect(request.cancelled).toBe(true);
    expect(notice).not.toHaveBeenCalled();
    expect(store.loading()).toBe(false);
  });
  it('ACKs only authorized merged items, retries failed ACKs and deduplicates successful receipts', () => {
    const item = {
      id: 'ack-one',
      message: 'Authorized update',
      acknowledgementEligible: true,
      acknowledgedAtUtc: null,
    };
    store.refresh();
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [item], total: 1 });
    expect(store.items()).toEqual([item]);
    http
      .expectOne((request) => request.url.endsWith('/ack-one/ack'))
      .flush({}, { status: 503, statusText: 'Unavailable' });
    changes.next();
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [item], total: 1 });
    http
      .expectOne((request) => request.url.endsWith('/ack-one/ack'))
      .flush(null, { status: 204, statusText: 'No Content' });
    changes.next();
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [item], total: 1 });
    http.expectNone((request) => request.url.endsWith('/ack-one/ack'));
    notifications.next('unfetched');
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [], total: 0 });
    http.expectNone((request) => request.url.endsWith('/unfetched/ack'));
  });
  it('cancels ACKs on logout and keeps read markers independent', () => {
    store.refresh();
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [{ id: 'pending', acknowledgementEligible: true }], total: 1 });
    const receipt = http.expectOne((request) => request.url.endsWith('/pending/ack'));
    ended.next();
    expect(receipt.cancelled).toBe(true);
    store.markRead('read-only');
    http
      .expectOne((request) => request.url.endsWith('/read-only/read'))
      .flush(null, { status: 204, statusText: 'No Content' });
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [], total: 0 });
    http.expectNone((request) => request.url.endsWith('/read-only/ack'));
  });
});
