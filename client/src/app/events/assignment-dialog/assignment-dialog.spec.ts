import { ApplicationRef } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { TestRequest } from '@angular/common/http/testing';
import type { MatDialogRef } from '@angular/material/dialog';
import type { AssignmentDialogData } from './assignment-dialog';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { provideApi } from '@app/api/generated/provide-api';
import type { TechnicianSummary } from '@app/api/generated/model/technicianSummary';
import { limits } from '@app/infrastructure/limits';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AssignmentDialog } from './assignment-dialog';

describe('assignment selection dialog', () => {
  let http: HttpTestingController;
  const person: TechnicianSummary = {
    id: 'tech-one',
    name: 'Ari',
    online: false,
    activeWorkload: 3,
  };
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    TestBed.inject(MatDialog).closeAll();
    http.verify();
  });
  async function settle(): Promise<void> {
    TestBed.tick();
    await TestBed.inject(ApplicationRef).whenStable();
  }
  function button(text: string): HTMLButtonElement {
    const value = [...document.querySelectorAll('mat-dialog-container button')].find(
      (item) => item.textContent.trim() === text,
    );
    if (!(value instanceof HTMLButtonElement)) throw new Error(`Missing ${text} button`);
    return value;
  }
  function request(skip = 0): TestRequest {
    const pending = http.expectOne((value) => value.url.endsWith('/technicians'));
    expect(pending.request.params.get('skip')).toBe(String(skip));
    expect(pending.request.params.get('take')).toBe(String(limits.pageSize));
    return pending;
  }
  function open(): MatDialogRef<AssignmentDialog, TechnicianSummary> {
    const config = new MatDialogConfig<AssignmentDialogData>();
    config.data = { title: 'Assign technician', confirmation: 'Assign' };
    return TestBed.inject(MatDialog).open<
      AssignmentDialog,
      AssignmentDialogData,
      TechnicianSummary
    >(AssignmentDialog, config);
  }
  it('requires a selection and returns the real offline technician with workload details', async () => {
    const ref = open();
    const closed = vi.fn();
    ref.afterClosed().subscribe(closed);
    await settle();
    expect(button('Assign').disabled).toBe(true);
    request().flush({ items: [person], total: 1 });
    await settle();
    expect(button('Assign').disabled).toBe(true);
    const select = document.querySelector<HTMLSelectElement>('mat-dialog-container select');
    if (!select) throw new Error('Missing technician selector');
    expect(select.textContent).toContain('Ari · 3 active');
    select.value = person.id;
    select.dispatchEvent(new Event('input'));
    select.dispatchEvent(new Event('change'));
    await settle();
    expect(button('Assign').disabled).toBe(false);
    button('Assign').click();
    await vi.waitFor(() => {
      expect(closed).toHaveBeenCalledWith(person);
    });
  });
  it('recovers a failed page and clears stale selection when paging', async () => {
    const ref = open();
    const closed = vi.fn();
    ref.afterClosed().subscribe(closed);
    request().flush({}, { status: 503, statusText: 'Unavailable' });
    await settle();
    expect(document.querySelector('mat-dialog-container [role="alert"]')?.textContent).toContain(
      'could not be loaded',
    );
    button('Retry technicians').click();
    request().flush({ items: [person], total: limits.pageSize + 1 });
    await settle();
    const select = document.querySelector<HTMLSelectElement>('mat-dialog-container select');
    if (!select) throw new Error('Missing technician selector');
    select.value = person.id;
    select.dispatchEvent(new Event('input'));
    select.dispatchEvent(new Event('change'));
    await settle();
    button('Next technicians').click();
    const next = request(limits.pageSize);
    await settle();
    expect(button('Assign').disabled).toBe(true);
    next.flush({
      items: [{ ...person, id: 'tech-two', name: 'Dana' }],
      total: limits.pageSize + 1,
    });
    await settle();
    expect(select.value).toBe('');
    expect(button('Assign').disabled).toBe(true);
    button('Previous technicians').click();
    request().flush({ items: [person], total: limits.pageSize + 1 });
    await settle();
    button('Keep assignment').click();
    await vi.waitFor(() => {
      expect(closed).toHaveBeenCalledWith('');
    });
  });
  it('cancels a pending technician read when the dialog closes', async () => {
    const ref = open();
    const pending = request();
    ref.close();
    await vi.waitFor(() => {
      expect(pending.cancelled).toBe(true);
    });
  });
});
