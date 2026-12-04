import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { EventCommandKind } from '@app/api/generated/model/eventCommandKind';
import { EventTrigger } from '@app/api/generated/model/eventTrigger';
import { provideApi } from '@app/api/generated/provide-api';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { EventMetrics } from '@app/events/event-metrics/event-metrics';
import { BrowserPush } from '@app/notifications/browser-push';
import { Subject } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { EventWorkspace } from './event-workspace';

describe('workspace-wide command recovery and inbox lifetime', () => {
  function arrange(): {
    http: HttpTestingController;
    fixture: ReturnType<typeof TestBed.createComponent<EventWorkspace>>;
    messages: Subject<object>;
  } {
    const changes = new Subject<void>();
    const ended = new Subject<void>();
    const messages = new Subject<object>();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
        provideRouter([{ path: 'child', component: EventMetrics }]),
        { provide: BrowserPush, useValue: { messages } },
        {
          provide: EventConnection,
          useValue: {
            changes,
            ended,
            notifications: new Subject<string>(),
            invalidate: () => {
              changes.next();
            },
          },
        },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(EventWorkspace);
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [], total: 0 });
    return { http, fixture, messages };
  }
  it('retries the original uncertain command through the visible workspace button', async () => {
    const { http, fixture } = arrange();
    const commands = fixture.debugElement.injector.get(EventCommands);
    const first = commands.execute('event-one', {
      kind: EventCommandKind.Transition,
      trigger: EventTrigger.Start,
      expectedVersion: 'original-version',
    });
    const sent = http.expectOne((request) => request.url.endsWith('/event-one/commands'));
    const original: unknown = sent.request.body;
    sent.error(new ProgressEvent('network'));
    expect(await first).toBe(false);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected workspace host.');
    expect(host.querySelector('[role="alert"]')?.textContent).toContain('unconfirmed');
    const retry = host.querySelector<HTMLButtonElement>('button');
    if (!retry) throw new Error('Expected retry control.');
    expect(retry.textContent).toContain('Retry previous action');
    retry.click();
    const resent = http.expectOne((request) => request.url.endsWith('/event-one/commands'));
    expect(resent.request.body).toEqual(original);
    resent.flush({ eventId: 'event-one', resultId: null, resultCode: 1 });
    await fixture.whenStable();
    http
      .expectOne((request) => request.url.endsWith('/notifications'))
      .flush({ items: [], total: 0 });
    await fixture.whenStable();
    expect(host.querySelector('button')).toBeNull();
    expect(host.querySelector('[role="alert"]')).toBeNull();
    fixture.destroy();
    http.verify();
  });
  it('refreshes the active inbox on browser push and cancels both reads and subscriptions on destroy', async () => {
    const { http, fixture, messages } = arrange();
    await fixture.whenStable();
    expect(messages.observed).toBe(true);
    messages.next({});
    const pending = http.expectOne((request) => request.url.endsWith('/notifications'));
    fixture.destroy();
    expect(pending.cancelled).toBe(true);
    expect(messages.observed).toBe(false);
    messages.next({});
    http.expectNone(() => true);
    http.verify();
  });
  it('focuses the route content after actual child-route activation', async () => {
    const { http, fixture } = arrange();
    await fixture.whenStable();
    await TestBed.inject(Router).navigateByUrl('/child');
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected workspace host.');
    expect(document.activeElement).toBe(host.querySelector('[tabindex="-1"]'));
    fixture.destroy();
    http.verify();
  });
});
