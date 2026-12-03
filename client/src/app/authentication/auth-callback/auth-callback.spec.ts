import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { OAuthService } from 'angular-oauth2-oidc';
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
        { provide: OAuthService, useValue: { state: '' } },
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
  it.each([
    [
      '/events/01a23c95-7389-7fe1-93fc-3bd8cc85a60e',
      '/events/01a23c95-7389-7fe1-93fc-3bd8cc85a60e',
    ],
    ['/notifications', '/notifications'],
    ['https://evil.example/events/01a23c95-7389-7fe1-93fc-3bd8cc85a60e', '/dispatcher/events'],
    ['//evil.example', '/dispatcher/events'],
    ['/events/not-an-id', '/dispatcher/events'],
    [
      '/events/01a23c95-7389-7fe1-93fc-3bd8cc85a60e?next=https://evil.example',
      '/dispatcher/events',
    ],
    ['%malformed', '/dispatcher/events'],
  ])('returns only to an allowed notification destination: %s', (state, destination) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: OAuthService,
          useValue: { state: state === '%malformed' ? state : encodeURIComponent(state) },
        },
        {
          provide: AuthService,
          useValue: {
            status: signal('authenticated'),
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
    expect(navigate).toHaveBeenCalledWith(destination);
  });
});
