import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NotificationKind } from '@app/api/generated/model/notificationKind';
import type { InboxItem } from '@app/api/generated/model/inboxItem';
import { provideApi } from '@app/api/generated/provide-api';
import { AuthService } from '@app/authentication/auth.service';
import { EventConnection } from '@app/events/event-connection';
import { InboxStore } from '@app/events/inbox-store';
import { provideGlobalGridOptions } from 'ag-grid-community';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { NotificationInbox } from './notification-inbox';

describe('notification inbox and real row renderer', () => {
  // JSDOM has no layout width: initialize the real grid with all columns visible.
  beforeEach(() => {
    provideGlobalGridOptions({ suppressColumnVirtualisation: true });
  });
  afterEach(() => {
    provideGlobalGridOptions({});
  });
  it.each(['Dispatcher', 'Technician'])(
    'keeps merge ACK separate from explicit read and uses the %s event link',
    async (role) => {
      const changes = new Subject<void>();
      const ended = new Subject<void>();
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideApi('https://api.tests.localhost'),
          provideRouter([]),
          InboxStore,
          { provide: AuthService, useValue: { roles: signal([role]) } },
          {
            provide: EventConnection,
            useValue: { changes, ended, notifications: new Subject<string>() },
          },
        ],
      });
      const fixture = TestBed.createComponent(NotificationInbox);
      const http = TestBed.inject(HttpTestingController);
      const row: InboxItem = {
        id: 'notice-1',
        eventId: 'event-1',
        kind: NotificationKind.EventCreated,
        title: 'Field update',
        message: 'Generic update',
        createdAtUtc: '2026-12-04T10:00:00Z',
        readAtUtc: null,
        acknowledgedAtUtc: null,
        acknowledgementEligible: true,
      };
      http
        .expectOne((request) => request.url.endsWith('/notifications'))
        .flush({ items: [row], total: 1 });
      http
        .expectOne((request) => request.url.endsWith('/notice-1/ack'))
        .flush(null, { status: 204, statusText: 'No Content' });
      await fixture.whenStable();
      const host: unknown = fixture.nativeElement;
      if (!(host instanceof HTMLElement)) throw new Error('Expected inbox host.');
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(host.querySelector('app-inbox-row-actions a')).not.toBeNull();
      });
      expect(host.querySelector('[role="grid"]')?.getAttribute('aria-label')).toBe('Notifications');
      expect(host.querySelector('app-inbox-row-actions a')?.getAttribute('href')).toBe(
        `/${role.toLowerCase()}/events/event-1`,
      );
      http.expectNone((request) => request.url.endsWith('/read'));
      const read = host.querySelector<HTMLButtonElement>('app-inbox-row-actions button');
      if (!read) throw new Error('Expected explicit read control.');
      read.click();
      http
        .expectOne((request) => request.url.endsWith('/notice-1/read'))
        .flush(null, { status: 204, statusText: 'No Content' });
      http
        .expectOne((request) => request.url.endsWith('/notifications'))
        .flush({
          items: [
            {
              ...row,
              readAtUtc: '2026-12-04T11:00:00Z',
              acknowledgedAtUtc: '2026-12-04T10:00:01Z',
            },
          ],
          total: 1,
        });
      await fixture.whenStable();
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(host.querySelector('app-inbox-row-actions button')).toBeNull();
      });
      expect(host.querySelector('app-inbox-row-actions a')).not.toBeNull();
      changes.next();
      const pending = http.expectOne((request) => request.url.endsWith('/notifications'));
      ended.next();
      expect(pending.cancelled).toBe(true);
      await fixture.whenStable();
      expect(host.textContent).not.toContain('Field update');
      fixture.destroy();
      http.verify();
    },
  );
});
