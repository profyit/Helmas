import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { provideApi } from '@app/api/generated/provide-api';
import { Subject } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { DispatcherEvents } from './dispatcher-events/dispatcher-events';
import { TechnicianEvents } from './technician-events/technician-events';
import { EventConnection } from './event-connection';
import { EventStore } from './event-store';

const row: EventSummary = {
  id: 'event-1',
  title: 'Pressure alarm',
  type: 'alarm',
  priority: EventPriority.High,
  status: EventStatus.Assigned,
  assignedTechnicianId: 'tech-1',
  occurredAtUtc: '2026-12-04T10:00:00Z',
  receivedAtUtc: '2026-12-04T10:01:00Z',
  updatedAtUtc: '2026-12-04T10:01:00Z',
  version: 'version',
};
const counts = {
  total: 30,
  active: 30,
  new: 0,
  assigned: 30,
  inProgress: 0,
  waiting: 0,
  closed: 0,
  cancelled: 0,
  low: 0,
  normal: 0,
  high: 30,
  critical: 0,
  asOfUtc: '2026-12-04T10:01:00Z',
};

describe('workspace page wiring', () => {
  it.each(['dispatcher', 'technician'] as const)(
    'renders %s events and routes keyboard/click actions to its own workspace',
    async (role) => {
      const changes = new Subject<void>();
      const ended = new Subject<void>();
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideApi('https://api.tests.localhost'),
          provideRouter([]),
          EventStore,
          { provide: EventConnection, useValue: { changes, ended } },
        ],
      });
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      const fixture =
        role === 'dispatcher'
          ? TestBed.createComponent(DispatcherEvents)
          : TestBed.createComponent(TechnicianEvents);
      const host: unknown = fixture.nativeElement;
      if (!(host instanceof HTMLElement)) throw new Error('Expected workspace host.');
      const http = TestBed.inject(HttpTestingController);
      http
        .expectOne((request) => request.url.endsWith('/events'))
        .flush({ items: [row], total: 30 });
      http.expectOne((request) => request.url.endsWith('/summary')).flush(counts);
      if (role === 'dispatcher')
        http
          .expectOne((request) => request.url.endsWith('/technicians'))
          .flush({ items: [{ id: 'tech-1', name: 'Technician One' }], total: 1 });
      await fixture.whenStable();
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(host.querySelector('[role="grid"]')?.getAttribute('aria-label')).toBe(
          role === 'dispatcher' ? 'Field events' : 'My events',
        );
      });
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(host.querySelector('[row-id="event-1"] [col-id="title"]')?.textContent).toContain(
          'Pressure alarm',
        );
      });
      const cell = host.querySelector<HTMLElement>('[row-id="event-1"] [col-id="title"]');
      if (!cell) throw new Error('Expected real grid title cell.');
      expect(cell.textContent).toContain('Pressure alarm');
      cell.focus();
      cell.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalledWith([`/${role}/events`, row.id]);
      });
      navigate.mockClear();
      cell.click();
      await vi.waitFor(() => {
        expect(navigate).toHaveBeenCalledWith([`/${role}/events`, row.id]);
      });
      const next = [...host.querySelectorAll<HTMLButtonElement>('nav button')].find(
        (button) => button.textContent.trim() === 'Next',
      );
      if (!next) throw new Error('Expected next page.');
      next.click();
      const page = http.expectOne((request) => request.url.endsWith('/events'));
      expect(page.request.params.get('Skip')).toBe('25');
      page.flush({ items: [], total: 30 });
      http.expectOne((request) => request.url.endsWith('/summary')).flush(counts);
      await fixture.whenStable();
      changes.next();
      const pending = http.match(() => true);
      ended.next();
      expect(pending.every((request) => request.cancelled)).toBe(true);
      await fixture.whenStable();
      expect(host.textContent).not.toContain('Pressure alarm');
      fixture.destroy();
      http.verify();
    },
  );
  it('dispatcher keeps event access usable when technician display names fail', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        provideRouter([]),
        {
          provide: EventConnection,
          useValue: { changes: new Subject<void>(), ended: new Subject<void>() },
        },
      ],
    });
    const fixture = TestBed.createComponent(DispatcherEvents);
    const http = TestBed.inject(HttpTestingController);
    http
      .expectOne((request) => request.url.endsWith('/technicians'))
      .flush({}, { status: 503, statusText: 'Unavailable' });
    http.expectOne((request) => request.url.endsWith('/events')).flush({ items: [row], total: 1 });
    http.expectOne((request) => request.url.endsWith('/summary')).flush({ ...counts, total: 1 });
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected dispatcher host.');
    expect(host.querySelector('[role="alert"]')).toBeNull();
    expect(host.textContent).toContain('Pressure alarm');
    fixture.destroy();
    http.verify();
  });
});
