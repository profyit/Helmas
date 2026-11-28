import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { OAuthService } from 'angular-oauth2-oidc';
import { describe, expect, it, vi } from 'vitest';
import { AuthCallback } from './auth-callback';

describe('notification sign-in return', () => {
  it.each([
    ['authenticated', encodeURIComponent('/notifications'), true],
    ['signed-out', encodeURIComponent('/notifications'), false],
    ['authenticated', 'https://foreign.example/notifications', false],
  ] as const)('handles %s state %s with redirect %s', (status, state, redirected) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { status: signal(status), message: signal('') } },
        { provide: OAuthService, useValue: { state } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(AuthCallback);
    fixture.detectChanges();
    TestBed.tick();
    if (redirected) expect(navigate).toHaveBeenCalledWith('/notifications');
    else expect(navigate).not.toHaveBeenCalled();
  });
});
