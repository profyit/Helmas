import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService } from '@app/authentication/auth.service';
import { describe, expect, it, vi } from 'vitest';
import { NotificationLanding } from './notification-landing';

const eventId = '01a23c95-7389-7fe1-93fc-3bd8cc85a60e';

describe('notification event destination', () => {
  it.each([
    ['authenticated', 'dispatcher', eventId, `/dispatcher/events/${eventId}`],
    ['authenticated', 'technician', eventId, `/technician/events/${eventId}`],
    ['authenticated', 'dispatcher', null, '/dispatcher/inbox'],
    ['authenticated', 'dispatcher', 'invalid', '/dispatcher/inbox'],
    ['signed-out', 'dispatcher', eventId, null],
  ])('routes %s %s visitors for event %s', (status, role, id, destination) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id ? { id } : {}) } },
        },
        {
          provide: AuthService,
          useValue: {
            status: signal(status),
            homePath: signal(`/${role}/events`),
            inboxPath: signal(`/${role}/inbox`),
          },
        },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(NotificationLanding);
    fixture.detectChanges();
    TestBed.tick();
    if (destination) expect(navigate).toHaveBeenCalledWith(destination);
    else expect(navigate).not.toHaveBeenCalled();
  });
});
