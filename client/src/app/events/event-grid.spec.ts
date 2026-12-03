import { describe, expect, it } from 'vitest';
import { receivedAtColumn, timestampFilterParams } from './event-grid';

/** The filter hands the comparator local midnight of the picked day, as the date input does. */
const pickedDay = (year: number, month: number, day: number): Date => new Date(year, month - 1, day);
const compare = (filterDate: Date, cellValue: Date): number | undefined =>
  timestampFilterParams.comparator?.(filterDate, cellValue);

describe('timestampFilterParams', () => {
  it('matches every timestamp of the picked UTC day', () => {
    const picked = pickedDay(2026, 12, 3);
    expect(compare(picked, new Date('2026-12-03T00:00:00Z'))).toBe(0);
    expect(compare(picked, new Date('2026-12-03T10:35:56Z'))).toBe(0);
    expect(compare(picked, new Date('2026-12-03T23:59:59Z'))).toBe(0);
  });

  it('orders the neighbouring days against the picked day', () => {
    const picked = pickedDay(2026, 12, 3);
    expect(compare(picked, new Date('2026-12-02T23:59:59Z'))).toBe(-1);
    expect(compare(picked, new Date('2026-12-04T00:00:00Z'))).toBe(1);
  });

  it('keeps both boundary days of a range', () => {
    expect(timestampFilterParams.inRangeInclusive).toBe(true);
  });

  it('rejects a timestamp the filter must not match', () => {
    expect(timestampFilterParams.isValidDate?.(new Date('not a date'))).toBe(false);
    expect(timestampFilterParams.isValidDate?.(null)).toBe(false);
    expect(timestampFilterParams.isValidDate?.(new Date('2026-12-03T10:35:56Z'))).toBe(true);
  });

  it('is applied by the shared timestamp column', () => {
    expect(receivedAtColumn.filterParams).toBe(timestampFilterParams);
  });
});
