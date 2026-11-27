import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('API bearer boundary', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()] });
    vi.spyOn(TestBed.inject(AuthService), 'token').mockResolvedValue('test-access-token');
  });

  it('attaches bearer credentials only to API paths on the configured HTTPS origin', async () => {
    const http = TestBed.inject(HttpClient);
    const requests = TestBed.inject(HttpTestingController);
    for (const [url, authorized] of [
      ['https://localhost:5001/api/v1/auth/session', true],
      ['https://localhost.evil.invalid:5001/api/v1/events', false],
      ['https://foreign.invalid/api/v1/events', false],
      ['http://localhost:5001/api/v1/events', false],
      ['https://localhost:5001/connect/token', false],
    ] as const) {
      http.get(url).subscribe();
      await Promise.resolve();
      const request = requests.expectOne(url);
      expect(request.request.headers.has('Authorization')).toBe(authorized);
      request.flush({});
    }
    requests.verify();
  });
});
