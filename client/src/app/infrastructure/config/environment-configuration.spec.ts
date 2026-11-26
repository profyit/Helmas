import { describe, expect, it } from 'vitest';
import { validateEnvironment } from './environment-configuration';

describe('public environment configuration', () => {
  it('accepts an explicit HTTPS API origin and production mode', () => {
    expect(validateEnvironment({ apiBaseUrl: 'https://localhost:5001', production: true }))
      .toEqual({ apiBaseUrl: 'https://localhost:5001', production: true });
  });

  it.each([
    null, {}, { apiBaseUrl: 'https://localhost:5001', production: 'true' },
    { production: false, apiBaseUrl: 'http://localhost:5001' },
    { production: false, apiBaseUrl: 'https://user:secret@localhost' },
    { production: false, apiBaseUrl: 'https://localhost/path' },
    { production: false, apiBaseUrl: 'https://localhost?token=secret' },
  ])('rejects missing or unsafe environment values: %j', (value) => {
    expect(() => validateEnvironment(value)).toThrow();
  });
});
