import { describe, expect, it } from 'vitest';
import { parseRuntimeConfig } from './runtime-config';

describe('public runtime configuration', () => {
  it('accepts an explicit HTTPS API origin', () => {
    expect(parseRuntimeConfig({ apiBaseUrl: 'https://localhost:5001' }).apiBaseUrl).toBe('https://localhost:5001');
  });
  it.each([null, {}, { apiBaseUrl: 'http://localhost:5001' }, { apiBaseUrl: 'https://user:secret@localhost' },
    { apiBaseUrl: 'https://localhost/path' }, { apiBaseUrl: 'https://localhost?token=secret' }])
    ('rejects missing or unsafe configuration: %j', (value) => {
      expect(() => parseRuntimeConfig(value)).toThrow();
    });
});
