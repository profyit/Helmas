import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { describe, expect, it, vi } from 'vitest';
import { AuthCallback } from './auth-callback';

describe('post-login return', () => {
  it.each([
    ['authenticated', true],
    ['signed-out', false],
  ] as const)('navigates %s sessions to the workspace root (%s)', (status, redirected) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            status: signal(status),
            message: signal(''),
            homePath: signal('/dispatcher/events'),
          },
        },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(AuthCallback);
    fixture.detectChanges();
    TestBed.tick();
    if (redirected) expect(navigate).toHaveBeenCalledWith('/dispatcher/events');
    else expect(navigate).not.toHaveBeenCalled();
  });
});
