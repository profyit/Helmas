import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { EventAction } from '@app/api/generated/model/eventAction';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import type { EventDetail } from '@app/api/generated/model/eventDetail';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import { EventCommands } from '@app/events/event-commands';
import { describe, expect, it, vi } from 'vitest';
import { EventActions } from './event-actions';

describe('event action form', () => {
  it('submits an immutable comment through the real Angular form and keeps a conflicted draft', async () => {
    const execute = vi.fn().mockResolvedValue(false);
    TestBed.configureTestingModule({
      imports: [EventActions],
      providers: [
        {
          provide: EventCommands,
          useValue: { execute, busy: signal(false), hasPending: signal(false) },
        },
        { provide: MatDialog, useValue: { open: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(EventActions);
    const value: EventDetail = {
      event: {
        id: 'event-one',
        title: 'Pump',
        type: 'alarm',
        priority: EventPriority.Normal,
        status: EventStatus.InProgress,
        occurredAtUtc: '2026-11-27T10:00:00Z',
        receivedAtUtc: '2026-11-27T10:00:00Z',
        updatedAtUtc: '2026-11-27T10:00:00Z',
        version: 'AAAA',
        allowedActions: [EventAction.AddComment],
      },
      sourceId: 'source',
      externalEventId: 'external',
      description: null,
      locationLabel: null,
      latitude: null,
      longitude: null,
    };
    fixture.componentRef.setInput('detail', value);
    await fixture.whenStable();
    const element: unknown = fixture.nativeElement;
    if (!(element instanceof HTMLElement)) throw new Error('Missing action element');
    const textarea = element.querySelector('textarea');
    const form = element.querySelector('form');
    if (!textarea || !form) throw new Error('Comment form is missing');
    textarea.value = 'Keep my field note';
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect(execute).toHaveBeenCalledExactlyOnceWith('event-one', {
      expectedVersion: 'AAAA',
      kind: EventCommandKind.AddComment,
      text: 'Keep my field note',
    });
    expect(textarea.value).toBe('Keep my field note');
    execute.mockResolvedValue(true);
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect(textarea.value).toBe('');
  });
});
