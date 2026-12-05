import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventDetail as EventDetailModel } from '@app/api/generated/model/eventDetail';
import { provideApi } from '@app/api/generated/provide-api';
import { AuthService } from '@app/authentication/auth.service';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { BehaviorSubject, Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { EventDetail } from './event-detail';

describe('event detail snapshots and private data lifecycle', () => {
  let fixture: ComponentFixture<EventDetail>;
  let root: HTMLElement;
  let http: HttpTestingController;
  let route: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let changes: Subject<void>;
  let ended: Subject<void>;
  const roles = signal(['Technician']);
  const detail = (id: string): EventDetailModel => ({
    event: {
      id,
      title: `Private event ${id}`,
      type: 'alarm',
      priority: EventPriority.High,
      status: EventStatus.Assigned,
      occurredAtUtc: '2026-12-04T10:00:00Z',
      receivedAtUtc: '2026-12-04T10:01:00Z',
      updatedAtUtc: '2026-12-04T10:01:00Z',
      version: 'version',
      allowedActions: [],
    },
    sourceId: 'source',
    externalEventId: 'external',
    description: 'Private description',
    locationLabel: 'Pump station',
    latitude: 32,
    longitude: 34,
  });
  beforeEach(async () => {
    roles.set(['Technician']);
    route = new BehaviorSubject(convertToParamMap({ id: 'first' }));
    changes = new Subject<void>();
    ended = new Subject<void>();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        provideRouter([]),
        EventCommands,
        { provide: AuthService, useValue: { roles, userId: signal('technician') } },
        { provide: ActivatedRoute, useValue: { paramMap: route } },
        {
          provide: EventConnection,
          useValue: {
            changes,
            ended,
            invalidate: () => {
              changes.next();
            },
          },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(EventDetail);
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected detail host.');
    root = host;
    await fixture.whenStable();
  });
  afterEach(() => {
    http.verify();
  });
  function flush(id: string, count = 1): void {
    http.expectOne((request) => request.url.endsWith(`/events/${id}`)).flush(detail(id));
    http
      .expectOne((request) => request.url.endsWith(`/events/${id}/history`))
      .flush({ items: [], total: count });
    http
      .expectOne((request) => request.url.endsWith(`/events/${id}/comments`))
      .flush({
        items: [
          {
            id: 'comment',
            authorUserId: 'technician',
            text: 'Observed pressure loss',
            authorName: 'Technician One',
            createdAtUtc: '2026-12-04T10:00:00Z',
          },
        ],
        total: count,
      });
  }
  function button(text: string): HTMLButtonElement {
    const found = [...root.querySelectorAll('button')].find(
      (value) => value.textContent.trim() === text,
    );
    if (!found) throw new Error(`Missing ${text}`);
    return found;
  }
  it('renders real child controls and keeps history/comment paging independent', async () => {
    flush('first', 30);
    await fixture.whenStable();
    expect(root.querySelector('h2')?.textContent).toBe('Private event first');
    expect(root.textContent).toContain('Observed pressure loss');
    expect(root.textContent).toContain('Coordinates: 32, 34');
    expect(root.querySelector('a')?.getAttribute('href')).toBe('/technician/events');
    expect(button('Previous comments').disabled).toBe(true);
    button('Next comments').click();
    const nextComments = http.expectOne((request) => request.url.endsWith('/comments'));
    expect(nextComments.request.params.get('skip')).toBe('25');
    nextComments.flush({ items: [], total: 30 });
    const history = http.expectOne((request) => request.url.endsWith('/history'));
    expect(history.request.params.get('skip')).toBe('0');
    history.flush({ items: [], total: 30 });
    http.expectOne((request) => request.url.endsWith('/events/first')).flush(detail('first'));
    await fixture.whenStable();
    button('Next history').click();
    const pagedHistory = http.expectOne((request) => request.url.endsWith('/history'));
    expect(pagedHistory.request.params.get('skip')).toBe('25');
    pagedHistory.flush({ items: [], total: 30 });
    const sameComments = http.expectOne((request) => request.url.endsWith('/comments'));
    expect(sameComments.request.params.get('skip')).toBe('25');
    sameComments.flush({ items: [], total: 30 });
    http.expectOne((request) => request.url.endsWith('/events/first')).flush(detail('first'));
    await fixture.whenStable();
  });
  it('cancels previous snapshots on navigation and clears private content after access loss', async () => {
    const stale = http.match(() => true);
    route.next(convertToParamMap({ id: 'second' }));
    expect(stale).toHaveLength(3);
    expect(stale.every((request) => request.cancelled)).toBe(true);
    flush('second');
    await fixture.whenStable();
    expect(root.textContent).not.toContain('Private event first');
    changes.next();
    const reads = http.match(() => true);
    const event = reads.find((request) => request.request.url.endsWith('/events/second'));
    if (!event) throw new Error('Expected refreshed detail request.');
    event.flush({}, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    expect(reads.filter((request) => request !== event).every((request) => request.cancelled)).toBe(
      true,
    );
    expect(root.querySelector('article')).toBeNull();
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('no longer have access');
    button('Refresh event').click();
    flush('second');
    await fixture.whenStable();
    expect(root.querySelector('article')).not.toBeNull();
  });
  it('refetches comments after an accepted command and renders the new comment without an error', async () => {
    // The shared fixture grants no actions, so grant AddComment for this scenario only.
    const granted = detail('first');
    granted.event.allowedActions = [EventAction.AddComment];
    http.expectOne((request) => request.url.endsWith('/events/first')).flush(granted);
    http
      .expectOne((request) => request.url.endsWith('/events/first/history'))
      .flush({ items: [], total: 0 });
    http
      .expectOne((request) => request.url.endsWith('/events/first/comments'))
      .flush({ items: [], total: 0 });
    await fixture.whenStable();
    const textarea = root.querySelector('textarea');
    const form = root.querySelector('form');
    if (!textarea || !form) throw new Error('Comment form is missing');
    textarea.value = 'Dispatcher note for technician';
    textarea.dispatchEvent(new Event('input'));
    textarea.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await fixture.whenStable();
    http
      .expectOne((request) => request.url.endsWith('/commands'))
      .flush({ resultId: 'result', status: 'Completed' });
    await fixture.whenStable();
    // The successful command invalidates live data, so the whole snapshot refetches.
    const reads = http.match(() => true);
    const comments = reads.find((request) => request.request.url.endsWith('/comments'));
    if (!comments) throw new Error('Comments were not refetched after the command.');
    comments.flush({
      items: [
        {
          id: 'comment-2',
          authorUserId: 'dispatcher',
          text: 'Dispatcher note for technician',
          authorName: 'Dispatcher One',
          createdAtUtc: '2026-12-04T11:00:00Z',
        },
      ],
      total: 1,
    });
    reads
      .filter((request) => request !== comments)
      .forEach((request) => {
        if (request.request.url.endsWith('/history')) request.flush({ items: [], total: 0 });
        else request.flush(granted);
      });
    await fixture.whenStable();
    expect(root.querySelector('[role="alert"]')).toBeNull();
    expect(root.querySelector('[aria-label="Comments"]')?.textContent).toContain(
      'Dispatcher note for technician',
    );
  });
  it('cancels logout/destruction reads and does not request data for a missing route ID', async () => {
    flush('first');
    await fixture.whenStable();
    changes.next();
    const pending = http.match(() => true);
    ended.next();
    await fixture.whenStable();
    expect(pending.every((request) => request.cancelled)).toBe(true);
    expect(root.querySelector('article')).toBeNull();
    route.next(convertToParamMap({}));
    http.expectNone(() => true);
    fixture.destroy();
    changes.next();
    http.expectNone(() => true);
  });
});
