import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  type TestRequest,
} from '@angular/common/http/testing';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import { AssignmentRequestStatus } from '@app/api/generated/model/assignmentRequestStatus';
import type { RequestSummary } from '@app/api/generated/model/requestSummary';
import { provideApi } from '@app/api/generated/provide-api';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AssignmentRequests } from './assignment-requests';

describe('assignment request page behavior', () => {
  let fixture: ComponentFixture<AssignmentRequests>;
  let http: HttpTestingController;
  let root: HTMLElement;
  let changes: Subject<void>;
  let ended: Subject<void>;
  const row: RequestSummary = {
    id: 'request-1',
    eventId: 'event-1',
    eventTitle: 'Pump repair',
    technicianId: 'tech-1',
    technicianName: 'Technician One',
    status: AssignmentRequestStatus.Pending,
    requestedAtUtc: '2026-12-04T10:00:00Z',
    decidedAtUtc: null,
    version: 'request-version',
    eventVersion: 'event-version',
    allowedActions: [],
  };
  beforeEach(async () => {
    changes = new Subject<void>();
    ended = new Subject<void>();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        EventCommands,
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
    fixture = TestBed.createComponent(AssignmentRequests);
    fixture.componentRef.setInput('eventId', 'event-1');
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected assignment request host.');
    root = host;
    await fixture.whenStable();
  });
  afterEach(() => {
    http.verify();
  });
  const requests = (): TestRequest =>
    http.expectOne((request) => request.url.endsWith('/assignment-requests'));
  const button = (text: string): HTMLButtonElement => {
    const found = [...root.querySelectorAll('button')].find(
      (value) => value.textContent.trim() === text,
    );
    if (!found) throw new Error(`Missing button ${text}`);
    return found;
  };
  it('keeps event, status and paging scopes consistent and resets paging when the filter changes', async () => {
    const first = requests();
    expect(first.request.params.get('eventId')).toBe('event-1');
    expect(first.request.params.get('status')).toBe(String(AssignmentRequestStatus.Pending));
    first.flush({ items: [row], total: 30 });
    await fixture.whenStable();
    expect(root.textContent).toContain('Pump repair');
    expect(button('Previous requests').disabled).toBe(true);
    button('Next requests').click();
    const next = requests();
    expect(next.request.params.get('skip')).toBe('25');
    next.flush({ items: [row], total: 30 });
    await fixture.whenStable();
    const select = root.querySelector('select');
    if (!select) throw new Error('Expected status selector.');
    select.value = '';
    select.dispatchEvent(new Event('input', { bubbles: true }));
    select.dispatchEvent(new Event('change', { bubbles: true }));
    await fixture.whenStable();
    const all = requests();
    expect(all.request.params.get('skip')).toBe('0');
    expect(all.request.params.has('status')).toBe(false);
    all.flush({ items: [], total: 0 });
    await fixture.whenStable();
    expect(root.textContent).toContain('No matching requests.');
  });
  it.each([
    [EventAction.RequestApproved, 'Approve', EventCommandKind.ApproveRequest],
    [EventAction.RequestRejected, 'Reject', EventCommandKind.RejectRequest],
    [EventAction.RequestWithdrawn, 'Withdraw', EventCommandKind.WithdrawRequest],
  ])(
    'submits decision %s with the reviewed event and request versions',
    async (action, label, kind) => {
      requests().flush({ items: [{ ...row, allowedActions: [action] }], total: 1 });
      await fixture.whenStable();
      button(label).click();
      const command = http.expectOne((request) => request.url.endsWith('/event-1/commands'));
      expect(command.request.body).toMatchObject({
        kind,
        expectedVersion: row.eventVersion,
        requestId: row.id,
        requestVersion: row.version,
      });
      expect(command.request.body).toHaveProperty('operationId');
      command.flush({ eventId: row.eventId, resultId: row.id, resultCode: 1 });
      await fixture.whenStable();
      requests().flush({ items: [], total: 0 });
      await fixture.whenStable();
      expect(root.textContent).not.toContain('Pump repair');
    },
  );
  it('handles errors, live cancellation, logout and destruction without retaining private rows', async () => {
    requests().flush({}, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Retry');
    button('Refresh requests').click();
    const stale = requests();
    changes.next();
    expect(stale.cancelled).toBe(true);
    requests().flush({ items: [row], total: 1 });
    await fixture.whenStable();
    changes.next();
    const pending = requests();
    ended.next();
    expect(pending.cancelled).toBe(true);
    await fixture.whenStable();
    expect(root.textContent).not.toContain('Pump repair');
    fixture.destroy();
    changes.next();
    http.expectNone((request) => request.url.endsWith('/assignment-requests'));
  });
});
