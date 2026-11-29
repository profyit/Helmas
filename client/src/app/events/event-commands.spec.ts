import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { EventCommand } from '@app/api/generated/model/eventCommand';
import { CommandResultCode } from '@app/api/generated/model/commandResultCode';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventTrigger } from '@app/api/generated/model/eventTrigger';
import { provideApi } from '@app/api/generated/provide-api';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { EventCommands } from './event-commands';
import { EventConnection } from './event-connection';

describe('business command recovery', () => {
  const ended = new Subject<void>();
  const invalidate = vi.fn();
  let http: HttpTestingController;
  let commands: EventCommands;
  beforeEach(() => {
    invalidate.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        EventCommands,
        { provide: EventConnection, useValue: { ended, invalidate } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    commands = TestBed.inject(EventCommands);
  });
  afterEach(() => {
    http.verify();
  });
  it('retains the original operation and version after a lost response and prevents a new action', async () => {
    const pending = commands.execute('one', {
      expectedVersion: 'AAAA',
      kind: EventCommandKind.Transition,
      trigger: EventTrigger.Start,
    });
    const first = http.expectOne((request) => request.url.endsWith('/one/commands'));
    const body: unknown = first.request.body;
    expect(body).toHaveProperty('operationId');
    expect(body).toMatchObject({ expectedVersion: 'AAAA' });
    first.error(new ProgressEvent('network'));
    expect(await pending).toBe(false);
    expect(commands.hasPending()).toBe(true);
    expect(
      await commands.execute('two', {
        expectedVersion: 'BBBB',
        kind: EventCommandKind.AddComment,
        text: 'draft',
      }),
    ).toBe(false);
    const retry = commands.retry();
    const second = http.expectOne((request) => request.url.endsWith('/one/commands'));
    expect(second.request.body as EventCommand).toEqual(body);
    second.flush({ eventId: 'one', resultId: null, resultCode: CommandResultCode.Completed });
    expect(await retry).toBe(true);
    expect(commands.hasPending()).toBe(false);
    expect(invalidate).toHaveBeenCalledOnce();
  });
  it('refreshes a conflict without automatically resubmitting changed input', async () => {
    const pending = commands.execute('one', {
      expectedVersion: 'AAAA',
      kind: EventCommandKind.ChangePriority,
      priority: EventPriority.High,
    });
    http
      .expectOne((request) => request.url.endsWith('/commands'))
      .flush({}, { status: 409, statusText: 'Conflict' });
    expect(await pending).toBe(false);
    expect(commands.error()).toContain('latest data');
    expect(commands.hasPending()).toBe(false);
    expect(invalidate).toHaveBeenCalledOnce();
  });
  it('ignores a late command completion after logout', async () => {
    const pending = commands.execute('one', {
      expectedVersion: 'AAAA',
      kind: EventCommandKind.Transition,
      trigger: EventTrigger.Start,
    });
    const request = http.expectOne((request) => request.url.endsWith('/commands'));
    ended.next();
    request.flush({ eventId: 'one' });
    expect(await pending).toBe(false);
    expect(invalidate).not.toHaveBeenCalled();
    expect(commands.error()).toBe('');
  });
});
