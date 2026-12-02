import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideApi } from '@app/api/generated/provide-api';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventSort } from '@app/api/generated/model/eventSort';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';
import { beforeEach, describe, expect, it } from 'vitest';
import { EventFilters } from './event-filters';

describe('event filter form', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [EventFilters],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
      ],
    });
  });

  it('floats select labels on first render so initial values are never overlapped', async () => {
    const fixture = TestBed.createComponent(EventFilters);
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
    for (const name of ['State', 'Priority', 'Sort', 'Direction']) {
      const label = host
        .querySelector(`select[aria-label="${name}"]`)
        ?.closest('mat-form-field')
        ?.querySelector('label[matformfieldfloatinglabel]');
      expect(label?.classList.contains('mdc-floating-label--float-above'), name).toBe(true);
    }
  });

  it('emits enum values as numbers instead of display text', async () => {
    const fixture = TestBed.createComponent(EventFilters);
    const applied: unknown[] = [];
    fixture.componentRef.instance.applied.subscribe((value) => applied.push(value));
    await fixture.whenStable();
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected component host.');
    const state = host.querySelector<HTMLSelectElement>('select[aria-label="State"]');
    const priority = host.querySelector<HTMLSelectElement>('select[aria-label="Priority"]');
    if (!state || !priority) throw new Error('Filter selects are required.');
    expect(selected(state)).toBe('Active');
    select(state, 'Assigned');
    select(priority, 'Critical');
    host
      .querySelector('form')
      ?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect(applied).toEqual([
      {
        status: EventStatusFilter.Assigned,
        priority: EventPriority.Critical,
        sort: EventSort.ReceivedAtUtc,
        descending: true,
      },
    ]);
    expect(selected(state)).toBe('Assigned');
  });
});

function selected(element: HTMLSelectElement): string {
  return element.options.item(element.selectedIndex)?.label ?? '';
}

function select(element: HTMLSelectElement, label: string): void {
  const option = Array.from(element.options).find((candidate) => candidate.label === label);
  if (!option) throw new Error(`Missing option ${label}.`);
  element.value = option.value;
  element.dispatchEvent(new Event('input'));
}
