import { TestBed } from '@angular/core/testing';
import type { SummaryCounts } from '@app/api/generated/model/summaryCounts';
import { describe, expect, it } from 'vitest';
import { EventMetrics } from './event-metrics';

describe('event summary cards', () => {
  it('renders each independently supplied status/priority count and removes stale totals when the snapshot clears', async () => {
    const fixture = TestBed.createComponent(EventMetrics);
    const host: unknown = fixture.nativeElement;
    if (!(host instanceof HTMLElement)) throw new Error('Expected metrics host.');
    await fixture.whenStable();
    expect(host.querySelector('[aria-label="Event totals"]')).toBeNull();
    const summary: SummaryCounts = {
      total: 50,
      active: 40,
      new: 10,
      assigned: 11,
      inProgress: 12,
      waiting: 7,
      closed: 6,
      cancelled: 4,
      low: 8,
      normal: 16,
      high: 17,
      critical: 9,
      asOfUtc: '2026-12-04T10:00:00Z',
    };
    fixture.componentRef.setInput('summary', summary);
    await fixture.whenStable();
    expect(
      [...host.querySelectorAll('article')].map((card) => card.getAttribute('aria-label')),
    ).toEqual([
      'Total: 50',
      'Active: 40',
      'New: 10',
      'Assigned: 11',
      'InProgress: 12',
      'Waiting: 7',
      'Closed: 6',
      'Cancelled: 4',
      'Low: 8',
      'Normal: 16',
      'High: 17',
      'Critical: 9',
    ]);
    fixture.componentRef.setInput('summary', null);
    await fixture.whenStable();
    expect(host.querySelectorAll('article')).toHaveLength(0);
  });
});
