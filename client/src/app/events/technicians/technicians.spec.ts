import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { provideApi } from '@app/api/generated/provide-api';
import { EventConnection } from '@app/events/event-connection';
import { limits } from '@app/infrastructure/limits';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { Technicians } from './technicians';

describe('technician dashboard event rows', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<Technicians>;
  let root: HTMLElement;
  let changes: Subject<void>;
  let ended: Subject<void>;
  const event: EventSummary = {
    id: '01a23c95-7389-7fe1-93fc-3bd8cc85a60e',
    title: 'Pump inspection',
    type: 'maintenance',
    priority: EventPriority.High,
    status: EventStatus.Assigned,
    version: 'version',
    assignedTechnicianId: 'first',
    occurredAtUtc: '2026-12-03T10:00:00Z',
    receivedAtUtc: '2026-12-03T10:00:00Z',
    updatedAtUtc: '2026-12-03T10:00:00Z',
  };

  beforeEach(() => {
    changes = new Subject<void>();
    ended = new Subject<void>();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        provideRouter([]),
        { provide: EventConnection, useValue: { changes, ended } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Technicians);
    root = fixture.nativeElement as HTMLElement;
    technicians();
  });
  afterEach(() => {
    fixture.destroy();
    http.verify();
  });

  function technicians(): void {
    http
      .expectOne((request) => request.url.endsWith('/technicians'))
      .flush({
        items: [
          { id: 'first', name: 'First technician', activeWorkload: 1, online: false },
          { id: 'second', name: 'Second technician', activeWorkload: 0, online: true },
        ],
        total: 2,
        skip: 0,
        take: limits.pageSize,
      });
    fixture.detectChanges();
  }
  function click(name: string): void {
    const button = Array.from(root.querySelectorAll('button')).find(
      (value) => (value.getAttribute('aria-label') ?? value.textContent.trim()) === name,
    );
    if (!button) throw new Error(`Missing button: ${name}`);
    button.click();
    fixture.detectChanges();
    TestBed.tick();
  }
  function events(
    technicianId: string,
    items: EventSummary[] = [],
    total = items.length,
    skip = 0,
  ): void {
    const requests = http.match(
      (request) => request.url.endsWith('/events') || request.url.endsWith('/summary'),
    );
    expect(requests).toHaveLength(2);
    for (const request of requests) {
      expect(request.request.params.get('TechnicianId')).toBe(technicianId);
      expect(request.request.params.get('Status')).toBe(String(EventStatusFilter.Active));
      if (request.request.url.endsWith('/events')) {
        expect(request.request.params.get('Skip')).toBe(String(skip));
        expect(request.request.params.get('Take')).toBe(String(limits.pageSize));
        request.flush({ items, total, skip, take: limits.pageSize });
      } else request.flush({ total, active: total });
    }
    fixture.detectChanges();
  }

  it('loads only an expanded technician and renders event links with status and priority', () => {
    http.expectNone((request) => request.url.endsWith('/events'));
    click('Show events for First technician');
    events('first', [event]);
    expect(root.querySelector('a')?.getAttribute('href')).toBe(`/dispatcher/events/${event.id}`);
    expect(root.textContent).toContain('Assigned');
    expect(root.textContent).toContain('High');
    expect(root.querySelector('[aria-expanded="true"]')?.getAttribute('aria-label')).toBe(
      'Hide events for First technician',
    );
    click('Show events for Second technician');
    events('second');
    expect(root.textContent).not.toContain('Pump inspection');
    expect(root.textContent).toContain('No active events are assigned to this technician.');
  });

  it('cancels pending row reads when switching or collapsing technicians', () => {
    click('Show events for First technician');
    const first = http.match(() => true);
    click('Show events for Second technician');
    expect(first).toHaveLength(2);
    expect(first.every((request) => request.cancelled)).toBe(true);
    const second = http.match(() => true);
    click('Hide events for Second technician');
    expect(second.every((request) => request.cancelled)).toBe(true);
    expect(root.querySelector('app-technician-event-list')).toBeNull();
  });

  it('preserves technician and active filters when paging and reconciling live changes', () => {
    click('Show events for First technician');
    events('first', [event], limits.pageSize + 1);
    click('Next events');
    events('first', [event], limits.pageSize + 1, limits.pageSize);
    changes.next();
    technicians();
    events('first', [], 0, limits.pageSize);
    expect(root.textContent).toContain('No active events are assigned to this technician.');
    ended.next();
    fixture.detectChanges();
    expect(root.querySelector('app-technician-event-list')).toBeNull();
  });

  it('shows recoverable read errors and retries the same technician scope', () => {
    click('Show events for First technician');
    const summary = http.expectOne((request) => request.url.endsWith('/summary'));
    http
      .expectOne((request) => request.url.endsWith('/events'))
      .flush({}, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    expect(summary.cancelled).toBe(true);
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Retry');
    click('Refresh events');
    events('first', [event]);
    expect(root.querySelector('[role="alert"]')).toBeNull();
    expect(root.textContent).toContain('Pump inspection');
  });
});
