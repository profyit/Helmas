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
});
