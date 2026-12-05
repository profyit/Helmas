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
import { firstValueFrom, Subject } from 'rxjs';

function detail(action: EventAction, version = 'AAAA', id = 'event-one'): EventDetail {
  return {
    event: {
      id,
      title: 'Pump',
      type: 'alarm',
      priority: EventPriority.Normal,
      status: EventStatus.InProgress,
      occurredAtUtc: '2026-11-27T10:00:00Z',
      receivedAtUtc: '2026-11-27T10:00:00Z',
      updatedAtUtc: '2026-11-27T10:00:00Z',
      version,
      allowedActions: [action],
    },
    sourceId: 'source',
    externalEventId: 'external',
    description: null,
    locationLabel: null,
    latitude: null,
    longitude: null,
  };
}

describe('event action form', () => {
  it.each([
    ['Assign', EventAction.Assign],
    ['Reassign', EventAction.Reassign],
    ['Close', EventAction.Close],
    ['Cancel', EventAction.Cancel],
  ] as const)(
    '%s retains the reviewed target/version and ignores confirmation after destruction',
    async (name, action) => {
      for (const destroyed of [false, true]) {
        const closed = new Subject<unknown>();
        const beforeClosed = new Subject<void>();
        const execute = vi.fn().mockResolvedValue(true);
        TestBed.configureTestingModule({
          providers: [
            {
              provide: EventCommands,
              useValue: { execute, busy: signal(false), hasPending: signal(false) },
            },
            {
              provide: MatDialog,
              useValue: {
                open: () => ({ afterClosed: () => closed, beforeClosed: () => beforeClosed }),
              },
            },
          ],
        });
        const fixture = TestBed.createComponent(EventActions);
        fixture.componentRef.setInput('detail', detail(action));
        await fixture.whenStable();
        const root = fixture.nativeElement as HTMLElement;
        const button = Array.from(root.querySelectorAll('button')).find(
          (value) => value.textContent.trim() === name,
        );
        if (!button) throw new Error('Missing action button.');
        button.click();
        if (destroyed) {
          fixture.destroy();
          expect(closed.observed).toBe(false);
        } else fixture.componentRef.setInput('detail', detail(action, 'BBBB', 'event-two'));
        beforeClosed.next();
        closed.next(
          action === EventAction.Assign || action === EventAction.Reassign
            ? { id: 'technician', name: 'Technician', online: false, activeWorkload: 0 }
            : true,
        );
        await fixture.whenStable();
        if (destroyed) expect(execute).not.toHaveBeenCalled();
        else
          expect(execute).toHaveBeenCalledExactlyOnceWith(
            'event-one',
            expect.objectContaining({ expectedVersion: 'AAAA' }),
          );
        fixture.destroy();
        TestBed.resetTestingModule();
      }
    },
  );

  it('preserves a newer comment draft when the submitted comment finishes', async () => {
    const response = new Subject<boolean>();
    const execute = vi.fn(() => firstValueFrom(response));
    TestBed.configureTestingModule({
      providers: [
        {
          provide: EventCommands,
          useValue: { execute, busy: signal(false), hasPending: signal(false) },
        },
        { provide: MatDialog, useValue: { open: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(EventActions);
    fixture.componentRef.setInput('detail', detail(EventAction.AddComment));
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const textarea = root.querySelector('textarea');
    const form = root.querySelector('form');
    if (!textarea || !form) throw new Error('Missing comment form.');
    textarea.value = 'Submitted comment';
    textarea.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    expect(execute).toHaveBeenCalledExactlyOnceWith(
      'event-one',
      expect.objectContaining({ text: 'Submitted comment' }),
    );
    textarea.value = 'New unsent draft';
    textarea.dispatchEvent(new Event('input'));
    response.next(true);
    await fixture.whenStable();
    expect(textarea.value).toBe('New unsent draft');
  });
  it('clears the field and shows no validation error after an accepted comment', async () => {
    const execute = vi.fn().mockResolvedValue(true);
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
    fixture.componentRef.setInput('detail', detail(EventAction.AddComment));
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const textarea = root.querySelector('textarea');
    const form = root.querySelector('form');
    if (!textarea || !form) throw new Error('Comment form is missing');
    textarea.value = 'Dispatcher note for technician';
    textarea.dispatchEvent(new Event('input'));
    textarea.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect(execute).toHaveBeenCalled();
    expect(textarea.value).toBe('');
    expect(root.querySelector('[role="alert"]')).toBeNull();
  });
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
