import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideApi } from '@app/api/generated/provide-api';
import { EventPriority } from '@app/api/generated/model/eventPriority';
import { EventSort } from '@app/api/generated/model/eventSort';
import { EventStatusFilter } from '@app/api/generated/model/eventStatusFilter';
import { describe, expect, it } from 'vitest';
import { EventFilters } from './event-filters';

describe('event filter form', () => {
  it('emits enum values as numbers instead of display text', async () => {
    TestBed.configureTestingModule({
      imports: [EventFilters],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApi('https://api.tests.localhost'),
      ],
    });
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
  element.dispatchEvent(new Event('change'));
}
