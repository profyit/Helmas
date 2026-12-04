import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventStatus } from '@app/api/generated/model/eventStatus';
import type { EventSummary } from '@app/api/generated/model/eventSummary';
import { SignIn } from '@app/authentication/sign-in/sign-in';
import { receivedAtColumn } from '@app/events/event-grid';
import { AllCommunityModule, createGrid } from 'ag-grid-community';
import { describe, expect, it, vi } from 'vitest';

describe('application dependency wiring', () => {
  it('real sign-in form validates input and sends antiforgery-protected credentials through AuthService', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: convertToParamMap({
                returnUrl: '/connect/authorize?client_id=field-events-client',
              }),
            },
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(SignIn);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected sign-in host.');
    const email = host.querySelector<HTMLInputElement>('input[type="email"]');
    const password = host.querySelector<HTMLInputElement>('input[type="password"]');
    const submit = host.querySelector<HTMLButtonElement>('button[type="submit"]');
    const form = host.querySelector('form');
    if (!email || !password || !submit || !form)
      throw new Error('Expected production sign-in controls.');
    const http = TestBed.inject(HttpTestingController);
    expect(submit.disabled).toBe(true);
    email.value = 'invalid';
    email.dispatchEvent(new Event('input', { bubbles: true }));
    password.value = 'Example-password-1!';
    password.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    http.expectNone(() => true);
    email.value = 'dispatcher@tests.localhost';
    email.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
    expect(submit.disabled).toBe(false);
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    http
      .expectOne((request) => request.url.endsWith('/account/antiforgery'))
      .flush({ requestToken: 'csrf-token' });
    await fixture.whenStable();
    const credentials = http.expectOne((request) => request.url.endsWith('/account/login'));
    expect(credentials.request.body).toEqual({
      email: 'dispatcher@tests.localhost',
      password: 'Example-password-1!',
    });
    expect(credentials.request.withCredentials).toBe(true);
    expect(credentials.request.headers.get('X-CSRF-TOKEN')).toBe('csrf-token');
    credentials.flush({}, { status: 401, statusText: 'Unauthorized' });
    await fixture.whenStable();
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(password.value).toBe('');
    });
    expect(host.querySelector('[role="alert"]')?.textContent).toContain('Sign-in failed');
    http.verify();
  });

  it('Community grid consumes the actual event timestamp column and stable event identity', () => {
    const element = document.createElement('div');
    document.body.appendChild(element);
    const row: EventSummary = {
      id: 'event-1',
      title: 'Field alert',
      type: 'alarm',
      priority: EventPriority.Normal,
      status: EventStatus.New,
      occurredAtUtc: '2026-12-04T10:00:00Z',
      receivedAtUtc: '2026-12-04T10:01:00Z',
      updatedAtUtc: '2026-12-04T10:01:00Z',
      version: 'AAAAAAAAAAA=',
    };
    const grid = createGrid<EventSummary>(
      element,
      {
        columnDefs: [receivedAtColumn],
        rowData: [row],
        getRowId: (parameters) => parameters.data.id,
      },
      { modules: [AllCommunityModule] },
    );
    try {
      expect(grid.getDisplayedRowCount()).toBe(1);
      expect(grid.getRowNode(row.id)?.data?.receivedAtUtc).toBe(row.receivedAtUtc);
      expect(grid.getColumn('receivedAtUtc')?.getColDef().filter).toBe('agDateColumnFilter');
      grid.applyTransaction({ update: [{ ...row, title: 'Updated field alert' }] });
      expect(grid.getDisplayedRowCount()).toBe(1);
      expect(grid.getRowNode(row.id)?.data?.title).toBe('Updated field alert');
    } finally {
      grid.destroy();
      element.remove();
    }
  });
});
