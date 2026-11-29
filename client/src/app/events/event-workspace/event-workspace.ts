import { DatePipe } from '@angular/common';
import type { ElementRef } from '@angular/core';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BrowserPush } from '@app/notifications/browser-push';
import { PushPreferences } from '@app/notifications/push-preferences/push-preferences';
import { AuthService } from '@app/authentication/auth.service';
import { ROLES } from '@app/authentication/roles';
import { EventCommands } from '@app/events/event-commands';
import { EventConnection } from '@app/events/event-connection';
import { InboxStore } from '@app/events/inbox-store';

@Component({
  selector: 'app-event-workspace',
  imports: [
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    MatButtonModule,
    MatSnackBarModule,
    DatePipe,
    PushPreferences,
  ],
  providers: [EventConnection, EventCommands, InboxStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './event-workspace.html',
  styleUrl: './event-workspace.scss',
})
export class EventWorkspace {
  private readonly routeContent = viewChild<ElementRef<HTMLElement>>('routeContent');
  protected focusView(): void {
    this.routeContent()?.nativeElement.focus();
  }
  protected readonly live = inject(EventConnection);
  protected readonly commands = inject(EventCommands);
  protected readonly inbox = inject(InboxStore);
  protected readonly auth = inject(AuthService);
  protected readonly roleNames = ROLES;
  constructor() {
    inject(BrowserPush)
      .messages.pipe(takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(() => {
        this.live.invalidate();
      });
    this.live.start();
  }
}
