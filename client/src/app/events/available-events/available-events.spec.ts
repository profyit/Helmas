import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideApi } from '@app/api/generated/provide-api';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { EMPTY } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { AvailableEvents } from './available-events';

describe('available search signal form', () => {
  it('submits native DOM input through FormRoot with schema-owned maximum length', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        { provide: EventConnection, useValue: { changes: EMPTY, ended: EMPTY } },
        { provide: EventCommands, useValue: { busy: signal(false), hasPending: signal(false) } },
      ],
    });
    const fixture = TestBed.createComponent(AvailableEvents);
    const http = TestBed.inject(HttpTestingController);
    http
      .expectOne((request) => request.url.endsWith('/available-events'))
      .flush({ items: [], total: 0 });
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
    const input = host.querySelector('input');
    const form = host.querySelector('form');
    if (!input || !form) throw new Error('Search input and form required.');
    expect(input.maxLength).toBe(200);
    input.value = 'Pump';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    const event = new Event('submit', { bubbles: true, cancelable: true });
    form.dispatchEvent(event);
    expect(event.defaultPrevented).toBe(true);
    http
      .expectOne(
        (request) => request.params.get('search') === 'Pump' && request.params.get('skip') === '0',
      )
      .flush({ items: [], total: 0 });
    await fixture.whenStable();
    input.value = 'x'.repeat(201);
    input.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    http.expectNone((request) => request.url.endsWith('/available-events'));
    expect(host.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true);
    http.verify();
  });
});
