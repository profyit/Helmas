import { EventPriority } from '@app/api/generated/model/eventPriority';
import { describe, expect, it } from 'vitest';
import { enumValue } from './event-values';

describe('native select contract values', () => {
  it.each([
    ['1', EventPriority.Low],
    ['4', EventPriority.Critical],
  ] as const)('accepts defined value %s', (input, expected) => {
    expect(enumValue(EventPriority, input)).toBe(expected);
  });
  it.each(['', '0', '5', '-1', '1.5', 'invalid', 'Infinity'])(
    'rejects absent, noninteger or unknown value %s',
    (input) => {
      expect(enumValue(EventPriority, input)).toBeUndefined();
    },
  );
});
